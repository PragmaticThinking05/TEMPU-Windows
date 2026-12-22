using MeltySynth;
using System.Text.Json;
using System.Runtime.InteropServices;

namespace Tempu;

// Hold one immutable bank. Each pattern has its own MIDI state and release envelopes.
sealed class Sampler
{
    const int Rate=44100;
    static readonly string BankPath=Environment.GetEnvironmentVariable("TEMPU_SOUNDFONT")
        ?? Path.Combine(AppContext.BaseDirectory,"SoundFonts","FluidR3_GM.sf2");
    static readonly Lazy<SoundFont> Bank=new(()=>
    {
        if (!Path.IsPathFullyQualified(BankPath) || !File.Exists(BankPath))
            throw new FileNotFoundException("SoundFont missing. Restore SoundFonts/FluidR3_GM.sf2 or set TEMPU_SOUNDFONT to an absolute GM .sf2 path.");
        return new SoundFont(BankPath);
    });
    readonly SemaphoreSlim queue=new(1);

    public static object Inventory() => new {
        bank=Path.GetFileName(BankPath),
        presets=Bank.Value.Presets.Where(p=>p.BankNumber==0 || (p.BankNumber==128 && p.PatchNumber==0))
            .Select(p=>new { bank=p.BankNumber, program=p.PatchNumber, name=p.Name }).ToArray()
    };

    public async Task<string> RenderAsync(JsonElement request)
    {
        await queue.WaitAsync();
        try { return await Task.Run(()=>Render(request)); }
        finally { queue.Release(); }
    }

    readonly record struct Midi(int Frame,int Key,int Velocity);
    static string Render(JsonElement request)
    {
        int program=request.GetProperty("program").GetInt32();
        double beat=request.GetProperty("beat").GetDouble();
        double period=request.GetProperty("period").GetDouble();
        var notes=request.GetProperty("notes");
        bool kit=program==128;
        if (program is <0 or >128 || beat is <0.25 or >1.5 || period<0.25 || period*beat>120 || notes.GetArrayLength()>2048)
            throw new InvalidDataException("Check sampled instrument, tempo and pattern length (maximum 120 seconds).");
        int frames=(int)Math.Round(period*beat*Rate,MidpointRounding.AwayFromZero);
        if (request.TryGetProperty("articulation",out var art) && art.ValueKind==JsonValueKind.String)
            return Orchestra.Render(request,notes,beat,frames);
        if (!Bank.Value.Presets.Any(p=>p.BankNumber==(kit?128:0) && p.PatchNumber==(kit?0:program)))
            throw new InvalidDataException($"SoundFont lacks requested program {program}.");
        
        var events=new List<Midi>();
        foreach (var note in notes.EnumerateArray())
        {
            double at=note[0].GetDouble(), length=note[2].GetDouble(), velocity=note[3].GetDouble();
            int key=note[1].GetInt32();
            if (key is <0 or >127 || at<0 || at>period || length is <0.01 or >128 || velocity is <0 or >1)
                throw new InvalidDataException("Invalid sampled note.");
            if (velocity==0 || at==period) continue;
            int first=(int)Math.Round(at*beat*Rate);
            int last=(int)Math.Round((at+length)*beat*Rate);
            events.Add(new(first,key,Math.Max(1,(int)Math.Round(velocity*127))));
            events.Add(new(Math.Min(last,frames),key,0));
        }
        var synth=new Synthesizer(Bank.Value,new SynthesizerSettings(Rate) {
            BlockSize=16, MaximumPolyphony=128, EnableReverbAndChorus=false
        }) { MasterVolume=1.0f };
        int channel=kit?9:0;
        synth.ProcessMidiMessage(channel,0xC0,kit?0:program,0);
        var left=new float[frames];
        var right=new float[frames];
        int cursor=0;
        void Advance(int target)
        {
            int count=target-cursor;
            if (count>0) synth.Render(left.AsSpan(cursor,count),right.AsSpan(cursor,count));
            cursor=target;
        }
        // Release the preceding strike before retriggering the same key.
        int[] held=new int[128];
        foreach (var e in events.OrderBy(e=>e.Frame).ThenBy(e=>e.Velocity==0?0:1))
        {
            Advance(e.Frame);
            if (e.Velocity!=0)
            {
                synth.NoteOn(channel,e.Key,e.Velocity);
                held[e.Key]++;
            }
            else if (--held[e.Key]==0) synth.NoteOff(channel,e.Key);
        }
        Advance(frames);
        // Preserve stereo and natural velocity differences across patterns. Only attenuate overload.
        float peak=0;
        for(int i=0;i<frames;i++) peak=Math.Max(peak,Math.Max(Math.Abs(left[i]),Math.Abs(right[i])));
        float gain=32767f*Math.Min(1f,0.98f/Math.Max(peak,0.0001f));
        var pcm=new short[2*frames];
        for(int i=0;i<frames;i++)
        {
            float scale=gain*Math.Min(1f,(frames-1-i)/220f);
            pcm[2*i]=(short)Math.Round(left[i]*scale);
            pcm[2*i+1]=(short)Math.Round(right[i]*scale);
        }
        return Convert.ToBase64String(MemoryMarshal.AsBytes(pcm.AsSpan()));
    }
}

