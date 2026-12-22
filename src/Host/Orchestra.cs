using System.Text.Json;
using System.Runtime.InteropServices;

namespace Tempu;

// VSCO CE zones use concert MIDI numbers and stereo PCM16 at 32 kHz.
static class Orchestra
{
    record Zone(string voice,string art,int key,int layer,int rr,int offset,int frames);
    static readonly string Root=Path.Combine(AppContext.BaseDirectory,"Orchestra");
    static readonly Lazy<Zone[]> Index=new(()=>JsonSerializer.Deserialize<Zone[]>(
        File.ReadAllBytes(Path.Combine(Root,"index.json"))) ?? throw new InvalidDataException("No orchestra index"));
    const int Rate=44100;
    public static string Render(JsonElement request, JsonElement notes, double beat, int frames)
    {
        string voice=request.GetProperty("voice").GetString()!;
        string initial=request.GetProperty("articulation").GetString()!;
        var zones=Index.Value.Where(z=>z.voice==voice).ToArray();
        if(zones.Length==0) throw new InvalidDataException("Unknown orchestral instrument");
        var changes=request.GetProperty("articulations").EnumerateArray()
            .Select(a=>(at:a[0].GetDouble(),art:a[1].GetString()!)).ToArray();
        var pcm=new float[2*frames];
        var samples=new Dictionary<int,short[]>();
        var takes=new Dictionary<(string,int,int),int>();
        using var file=File.OpenRead(Path.Combine(Root,zones[0].voice+".pcm"));
        long budget=Rate*900L;
        foreach(var note in notes.EnumerateArray().OrderBy(n=>n[0].GetDouble()))
        {
            double at=note[0].GetDouble(),velocity=note[3].GetDouble(),duration=note[2].GetDouble();
            int key=note[1].GetInt32();
            if (key is <0 or >127 || at<0 || at*beat>120 || duration is <0.01 or >128 || velocity is <0 or >1)
                throw new InvalidDataException("Invalid orchestral note");
            if (velocity==0) continue;
            string art=initial;
            foreach(var mark in changes) { if(mark.at>at) break; art=mark.art; }
            var choices=zones.Where(z=>z.art==art).ToArray();
            if(choices.Length==0) throw new InvalidDataException($"No {art} for {voice}");
            int root=choices.MinBy(z=>Math.Abs(z.key-key))!.key;
            int layer=choices.Where(z=>z.key==root).Max(z=>z.layer);
            if(velocity<.62) layer=0;
            var matches=choices.Where(z=>z.key==root && z.layer==layer).OrderBy(z=>z.rr).ToArray();
            var group=(art,root,layer);
            int turn=takes.GetValueOrDefault(group);
            takes[group]=turn+1;
            var zone=matches[turn%matches.Length];
            if(!samples.TryGetValue(zone.offset,out var data))
            {
                file.Position=zone.offset;
                data=new short[zone.frames*2];
                file.ReadExactly(MemoryMarshal.AsBytes(data.AsSpan()));
                samples[zone.offset]=data;
            }
            int start=(int)Math.Round(at*beat*Rate);
            double step=32000.0/Rate*Math.Pow(2,(key-root)/12.0);
            bool shortStroke=art is "pizzicato" or "spiccato" or "staccato";
            int hold=(int)Math.Round(duration*beat*Rate);
            int release=(int)(Rate*(shortStroke ? .24 : .16));
            int length=Math.Min(frames-start,hold+release);
            if((budget-=length)<0) throw new InvalidDataException("Reduce orchestral pattern density");
            float gain=(float)(velocity*(.70+.3*velocity))/32768;
            // Crossfade a stable middle region only for notes longer than a single sustain.
            int end=(int)(zone.frames*.74),begin=(int)(zone.frames*.29);
            int blend=Math.Min(6000,(end-begin)/3);
            bool loop=!shortStroke && zone.frames>20000 && length*step>zone.frames*.90;
            double pos=0;
            for(int i=0;i<length;i++,pos+=step)
            {
                if(loop && pos>=end) pos-=end-begin-blend;
                if(pos>=zone.frames-1) break;
                float env=i<hold?1:1-(i-hold)/(float)release;
                float g=gain*env*env;
                int j=(int)pos;
                float fraction=(float)(pos-j);
                for(int c=0;c<2;c++)
                {
                    int a=j*2+c;
                    float value=data[a]+fraction*(data[a+2]-data[a]);
                    if(loop && pos>=end-blend)
                    {
                        int b=a-2*(end-blend-begin);
                        float other=data[b]+fraction*(data[b+2]-data[b]);
                        float t=(float)((pos-end+blend)/blend);
                        value=value*MathF.Sqrt(1-t)+other*MathF.Sqrt(t);
                    }
                    pcm[2*(start+i)+c]+=g*value;
                }
            }
        }
        float peak=0;
        foreach(float value in pcm) peak=Math.Max(peak,Math.Abs(value));
        var output=new short[pcm.Length];
        float scale=32767*Math.Min(1,.975f/Math.Max(peak,.001f));
        for(int i=0;i<pcm.Length;i++)
            output[i]=(short)Math.Round(pcm[i]*scale*Math.Min(1,(frames-1-i/2)/220f));
        return Convert.ToBase64String(MemoryMarshal.AsBytes(output.AsSpan()));
    }
}

