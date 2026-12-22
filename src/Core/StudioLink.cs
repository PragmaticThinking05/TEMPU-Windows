using System.Text.Json;

namespace Tempu;

public sealed class StudioLink(string root, Projects projects) : IDisposable
{
    readonly string directory = Path.Combine(root,"Studio Link");
    string? session;
    string Item(string name) => Path.Combine(directory,name);
    void Clear()
    {
        foreach (var file in new[]{"state.json","score.json","proposal.json","receipt.json","hum.wav","excerpt.wav"})
            File.Delete(Item(file));
    }
    public void Dispose()
    {
        if (session == null) return;
        session=null;
        try { Clear(); } catch (IOException) { }
    }

    public object Handle(string op, string value, JsonElement msg)
    {
        if (op=="linkStart")
        {
            if (Directory.CreateDirectory(directory).Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("Invalid Studio Link directory");
            Clear();
            return session=Guid.NewGuid().ToString();
        }
        if (session==null || msg.GetProperty("session").GetString()!=session)
            throw new InvalidOperationException("Studio Link disconnected");
        switch (op)
        {
            case "testLink": Projects.Text(Item("proposal.json"),value,false); break;
            case "linkStop": Dispose(); break;
            case "linkClear": File.Delete(Item("hum.wav")); File.Delete(Item("excerpt.wav")); break;
            case "linkReceipt": Projects.Text(Item("receipt.json"),value); break;
            case "linkAudio" when value.Length<9000000:
                Projects.Write(Item(msg.GetProperty("hum").GetBoolean()?"hum.wav":"excerpt.wav"),
                    Projects.Wave(Convert.FromBase64String(value)));
                break;
            case "linkLayer" when value.Length<=7200000:
                var wav=Projects.Wave(Convert.FromBase64String(value));
                if (wav.Length is <17684 or >5292044 || wav.Length%4!=0 ||
                    BitConverter.ToInt32(wav,4)!=wav.Length-8 || BitConverter.ToInt32(wav,40)!=wav.Length-44 ||
                    !wav.AsSpan(8,32).SequenceEqual(Convert.FromHexString("57415645666D7420100000000100020044AC000010B102000400100064617461")))
                    throw new InvalidDataException("Expected stereo 44.1 kHz PCM16, 0.1 to 30 seconds");
                return new { asset=projects.Import(wav), name="Studio Link" };
            case "linkTick":
                string score=msg.GetProperty("score").GetString()!;
                if (score.Length>0) Projects.Text(Item("score.json"),score);
                if (value.Length>0) Projects.Text(Item("state.json"),value);
                var file=new FileInfo(Item("proposal.json"));
                if (!msg.GetProperty("ready").GetBoolean() || !file.Exists) return "";
                try
                {
                    if (file.Attributes.HasFlag(FileAttributes.ReparsePoint) || file.Length>8000000) return "invalid proposal";
                    return File.ReadAllText(file.FullName);
                }
                finally { file.Delete(); }
            default: throw new InvalidDataException("Invalid Studio Link request");
        }
        return true;
    }
}

