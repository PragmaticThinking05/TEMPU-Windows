using System.Text.Json;

namespace Tempu;

// Paths come exclusively from the caller. The model can only propose score data.
sealed class CodexJob : IDisposable
{
    readonly string? input;
    readonly string destination;
    readonly string stage;
    readonly Projects projects;
    readonly HashSet<string> written = [];
    int stems, calls;
    readonly List<Dictionary<string,long>> turns=[];
    readonly string model=Environment.GetEnvironmentVariable("TEMPU_CODEX_MODEL") ?? "default";
    readonly string effort=Environment.GetEnvironmentVariable("TEMPU_CODEX_EFFORT") ?? "";
    public object Request { get; }

    public CodexJob(string[] args, Projects storage)
    {
        projects = storage;
        bool edit = args.ElementAtOrDefault(1) == "edit";
        int n = edit ? 5 : 4;
        if (args.Length < n || args.Length > n+1 || args[1] is not ("compose" or "edit"))
            throw new ArgumentException("Usage: tempu codex compose <brief|-> <new-folder> [rate] or tempu codex edit <project> <brief|-> <new-folder> [rate]");
        int rate = 48000;
        if (args.Length > n && (!int.TryParse(args[n], out rate) || rate is not (44100 or 48000 or 96000)))
            throw new ArgumentException("Choose 44100, 48000 or 96000.");
        input = edit ? args[2] : null;
        destination = Path.TrimEndingDirectorySeparator(Path.GetFullPath(args[n-1]));
        if (Path.Exists(destination)) throw new IOException("Choose a new output directory.");
        string brief = args[n-2] == "-" ? Console.In.ReadToEnd() : args[n-2];
        if (string.IsNullOrWhiteSpace(brief) || brief.Length > 16000)
            throw new ArgumentException("Supply a nonempty music brief of at most 16000 characters.");
        Request = new { command="codex", action=args[1], brief, rate };
        string parent = Path.GetDirectoryName(destination) ?? throw new IOException("Invalid output location.");
        stage = Directory.CreateDirectory(Path.Combine(parent,".tempu-"+Guid.NewGuid().ToString("N"))).FullName;
    }

    public async Task<object> Handle(string op, string value)
    {
        string FileInStage(string name) => Path.Combine(stage,name);
        void Write(string name, byte[] data)
        {
            Projects.Write(FileInStage(name),data,false);
            written.Add(name);
        }
        switch (op)
        {
            case "input" when input!=null: return projects.Open(input);
            case "composePlan" when ++calls<=2:
                if (value.Length>150000) throw new InvalidDataException("Score too large for automatic planning.");
                var usage=new Dictionary<string,long>();
                turns.Add(usage);
                return await Agents.Ask("codex",value,model,effort,usage);
            case "acceptedPlan": Projects.Text(FileInStage("plan.json"),value,false); break;
            case "project": projects.Save(FileInStage("song.tempu"),value,false); break;
            case "mix": Write("mix.wav",Projects.Wave(Convert.FromBase64String(value))); break;
            case "scoreMidi":
                byte[] midi=Convert.FromBase64String(value);
                if (!midi.AsSpan().StartsWith("MThd"u8)) throw new InvalidDataException("Invalid MIDI");
                Write("score.mid",midi);
                break;
            case "stem" when stems<64:
                Directory.CreateDirectory(FileInStage("stems"));
                Write($"stems/{++stems:D2}.wav",Projects.Wave(Convert.FromBase64String(value)));
                break;
            case "publish":
                using (var doc=JsonDocument.Parse(value))
                {
                    var report=doc.RootElement;
                    if (!written.Contains("mix.wav") || !File.Exists(FileInStage("song.tempu")) ||
                        !File.Exists(FileInStage("plan.json")) || stems==0 || stems!=report.GetProperty("tracks").GetInt32() ||
                        report.GetProperty("midi").GetBoolean()!=written.Contains("score.mid"))
                        throw new InvalidDataException("Incomplete production");
                    Projects.Text(FileInStage("report.json"),value,false);
                    Projects.Text(FileInStage("usage.json"), JsonSerializer.Serialize(new {model,effort,turns}),false);
                    Directory.Move(stage,destination);
                    return new { directory=destination, calls, turns, report=report.Clone() };
                }
            default: throw new InvalidOperationException("Invalid production operation.");
        }
        return true;
    }

    public void Dispose()
    {
        if (Directory.Exists(stage)) Directory.Delete(stage,true);
    }
}
