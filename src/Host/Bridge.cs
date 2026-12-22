using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tempu;

sealed class Bridge
{
    readonly Form owner;
    readonly Sampler sampler=new();
    readonly StudioLink link;
    readonly CodexJob? job;
    readonly Projects projects;
    readonly string[]? args;
    string? folder, token;
    public object? Job { get; }

    public Bridge(Form form, Projects storage, string[]? arguments, StudioLink studioLink, CodexJob? production)
    {
        owner = form;
        link = studioLink;
        projects = storage;
        args = arguments;
        job = production;
        if (job!=null) { Job=job.Request; return; }
        if (args == null) return;
        string command = args.FirstOrDefault() ?? "";
        int count = command switch
        {
            "smoke" or "instruments" => 1, "inspect" => 2, "create" or "export-midi" or "import-midi" => 3,
            "edit" => 4, "render" or "export-stems" => args.Length == 4 ? 4 : 3, _ => 0
        };
        if (count == 0 || args.Length != count)
            throw new ArgumentException("See CLI.md for instruments, codex, create, edit, inspect, import-midi, export-midi, render, export-stems and smoke.");
        int rate = command is "render" or "export-stems" && count == 4 ? int.Parse(args[3]) : 44100;
        if (rate is not (44100 or 48000 or 96000)) throw new ArgumentException("Choose 44100, 48000 or 96000.");
        string? plan = null;
        if (command is "create" or "edit")
        {
            var input = args[^2];
            plan = input == "-" ? Console.In.ReadToEnd() : File.ReadAllText(input);
        }
        Job = new { command, rate, plan };
    }

    static string Safe(string s)
    {
        foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '_');
        return "TEMPU " + s[..Math.Min(96,s.Length)].TrimEnd(' ','.');
    }

    string? Pick(string filter, bool save = false, string name = "")
    {
        using FileDialog dialog = save ? new SaveFileDialog { FileName = Safe(name) } : new OpenFileDialog();
        dialog.Filter = filter;
        dialog.RestoreDirectory = true;
        return dialog.ShowDialog(owner) == DialogResult.OK ? dialog.FileName : null;
    }

    static byte[] Media(string value, bool midi)
    {
        byte[] bytes = Convert.FromBase64String(value);
        if (!midi) return Projects.Wave(bytes);
        if (!bytes.AsSpan().StartsWith("MThd"u8)) throw new InvalidDataException("Invalid MIDI");
        return bytes;
    }

    object Automation(string op, string value)
    {
        var a = args!;
        switch (op, a[0])
        {
            case ("input", "import-midi"): return Convert.ToBase64String(File.ReadAllBytes(a[1]));
            case ("input", "inspect" or "edit" or "render" or "export-midi" or "export-stems"): return projects.Open(a[1]);
            case ("project", "create" or "edit" or "import-midi"): projects.Save(a[^1], value, false); break;
            case ("output", "render" or "export-midi"): Projects.Write(a[2], Media(value, a[0]=="export-midi"), false); break;
            case ("output", "export-stems"):
                Directory.CreateDirectory(a[2]);
                Projects.Write(Path.Combine(a[2], $"{++stem:D2}.wav"), Media(value, false), false);
                break;
            default: throw new InvalidOperationException("Invalid job operation " + op);
        }
        return true;
    }
    int stem;

    public async Task<object?> Dispatch(string op, JsonElement msg)
    {
        string Field(string key) => msg.TryGetProperty(key,out var field) ? field.ToString() : "";
        string value = Field("value");
        if (op=="instrument") return await sampler.RenderAsync(msg);
        if (op=="bank") return await Task.Run(Sampler.Inventory);
        if (op == "read") return projects.Read(value);
        if (job!=null) return await job.Handle(op,value);
        if (args != null && args[0] != "smoke") return Automation(op, value);
        switch (op)
        {
            case "linkStart" or "linkStop" or "linkTick" or "linkClear" or "linkReceipt" or "linkAudio" or "linkLayer": return link.Handle(op,value,msg);
            case "musicAnalysis": return await Analysis.Analyze(value, Field("part"));
            case "split": return await Analysis.Split(projects,value);
            case "testLink" when args!=null: return link.Handle(op,value,msg);
            case "restore": return projects.Load("session.json");
            case "previous": return projects.Load("previous.json");
            case "autosave":
                if (msg.TryGetProperty("previous", out var previous)) projects.Store("previous.json", previous.GetString()!);
                projects.Store("session.json", value);
                return true;
            case "status": return args!=null ? new { local=false,codex=false,claude=false } : await Agents.Status();
            case "agent":
                var usage=new Dictionary<string,long>();
                var started=DateTimeOffset.UtcNow;
                bool ok=false;
                try
                {
                    string reply=await Agents.Ask(Field("provider"),value,Field("model"),Field("effort"),usage);
                    ok=true;
                    return reply;
                }
                finally
                {
                    if (msg.TryGetProperty("recordActivity",out var recordActivity) && recordActivity.ValueKind==JsonValueKind.True)
                    {
                        try
                        {
                            var log=JsonNode.Parse(projects.Load("activity.json","[]"))!.AsArray();
                            var entry=new JsonObject {
                                ["provider"]=Field("provider"), ["model"]=Field("model"), ["effort"]=Field("effort"),
                                ["session"]=Field("session"), ["title"]=Field("project"), ["kind"]=Field("kind"),
                                ["start"]=started.ToUnixTimeMilliseconds(), ["seconds"]=(DateTimeOffset.UtcNow-started).TotalSeconds, ["ok"]=ok
                            };
                            foreach(var (key,count) in usage) entry[key]=count;
                            log.Insert(0,entry);
                            if(log.Count>5000) log.RemoveAt(log.Count-1);
                            projects.Store("activity.json",log.ToJsonString());
                        }
                        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { }
                    }
                }
            case "login" when value=="codex":
                throw new InvalidOperationException("Run codex login in PowerShell, then refresh Agents.");
            case "auth": return await Agents.Auth();
            case "modelList": return new[] { new { id="default", efforts=new[]{"low","medium","high"} } };
            case "agentHistory": return JsonNode.Parse(projects.Load("activity.json","[]"));
            case "clearAgentHistory": projects.Store("activity.json","[]"); return true;
            case "loops": return Array.Empty<string>();
            case "tasteRead": return projects.Load("taste.json","[]");
            case "tasteReset": projects.Store("taste.json","[]"); return true;
            case "tasteVote":
                var votes = JsonNode.Parse(projects.Load("taste.json","[]"))!.AsArray();
                votes.Add(JsonNode.Parse(value));
                if (votes.Count > 120) votes.RemoveAt(0);
                projects.Store("taste.json", votes.ToJsonString());
                return votes.ToJsonString();
            case "officialBuild": case "macConnected": return false;
            case "version": return "0.3.0 Windows preview";
            case "lyriaStatus": return new { configured=false, usage=new { cap=0, used=0 } };
            case "crate": return JsonNode.Parse(projects.Load("crate.json","[]"));
            case "localRecord": case "crateUpdate":
                var rows = JsonNode.Parse(projects.Load("crate.json","[]"))!.AsArray();
                JsonNode record = op == "localRecord"
                    ? new JsonObject { ["asset"]=projects.Import(Media(value,false)), ["info"]=JsonNode.Parse(Field("info")), ["name"]=msg.GetProperty("info").GetProperty("name").GetString() }
                    : JsonNode.Parse(Field("record"))!;
                var existing = rows.FirstOrDefault(x => x?["asset"]?.ToString() == record["asset"]?.ToString());
                if (existing != null) rows.Remove(existing);
                rows.Insert(0,record);
                projects.Store("crate.json", rows.ToJsonString());
                return record;
            case "open":
                var path = Pick("TEMPU|*.tempu;*.relay");
                return path == null ? false : projects.Open(path);
            case "import": case "references":
                var file = Pick("Wave audio|*.wav");
                if (file == null) return false;
                var source = new { name = Path.GetFileNameWithoutExtension(file), asset = projects.Import(File.ReadAllBytes(file)) };
                return op == "import" ? source : new[] {source};
            case "save": case "midi": case "export":
                var target = Pick(op switch { "save"=>"TEMPU|*.tempu", "midi"=>"MIDI|*.mid", _=>"Wave|*.wav" },true,Field("name"));
                if (target == null) return false;
                if (op=="save") projects.Save(target, value);
                else Projects.Write(target, Media(value, op=="midi"));
                return true;
            case "stemFolder":
                using (var picker = new FolderBrowserDialog())
                {
                    if (picker.ShowDialog(owner)!=DialogResult.OK) return false;
                    folder = picker.SelectedPath;
                    return token = Guid.NewGuid().ToString();
                }
            case "stemFile" when folder != null && token == Field("token"):
                Projects.Write(Path.Combine(folder, Safe(Field("name"))+".wav"),Media(value,false),false);
                return true;
            default: throw new NotSupportedException($"{op} is unavailable in this Windows preview.");
        }
    }
}
