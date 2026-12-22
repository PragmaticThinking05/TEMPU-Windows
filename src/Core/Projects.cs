using System.Text;
using System.Text.Json.Nodes;

namespace Tempu;

public sealed class Projects(string root)
{
    public static void Write(string path, byte[] data, bool replace = true)
    {
        string temp = Path.GetFullPath(path) + "." + Guid.NewGuid() + ".tmp";
        try
        {
            File.WriteAllBytes(temp, data);
            File.Move(temp, path, replace);
        }
        finally { File.Delete(temp); }
    }

    public static void Text(string path, string value, bool replace = true) =>
        Write(path, Encoding.UTF8.GetBytes(value), replace);

    public string Load(string name, string fallback = "")
    {
        string path = Path.Combine(root, name);
        return File.Exists(path) ? File.ReadAllText(path) : fallback;
    }

    public void Store(string name, string json)
    {
        JsonNode.Parse(json);
        Text(Path.Combine(root, name), json);
    }

    public static byte[] Wave(byte[] data) =>
        data.Length >= 44 && data.AsSpan(0,4).SequenceEqual("RIFF"u8) &&
        data.AsSpan(8,4).SequenceEqual("WAVE"u8) ? data : throw new InvalidDataException("Expected RIFF/WAVE audio.");

    public string Import(byte[] data)
    {
        string id = Guid.NewGuid().ToString().ToUpperInvariant();
        Write(Path.Combine(root, id + ".wav"), Wave(data), false);
        return id;
    }

    public string Read(string id) => Convert.ToBase64String(
        File.ReadAllBytes(Path.Combine(root, Guid.ParseExact(id, "D") + ".wav")));

    static IEnumerable<JsonNode> Sources(JsonNode song) =>
        song["tracks"]!.AsArray().Concat(song["references"]?.AsArray() ?? []).OfType<JsonNode>()
            .Where(track => track["asset"] != null);

    public string Open(string path)
    {
        var file = JsonNode.Parse(File.ReadAllText(path)) ?? throw new InvalidDataException("Empty project");
        var song = file["song"] ?? throw new InvalidDataException("Missing song");
        var audio = file["audio"]?.AsObject() ?? throw new InvalidDataException("Missing audio map");
        Dictionary<string,string> ids = [];
        foreach (var track in Sources(song))
        {
            string id = track["asset"]!.GetValue<string>();
            if (!ids.TryGetValue(id, out var local))
                ids[id] = local = Import(Convert.FromBase64String(audio[id]?.GetValue<string>()
                    ?? throw new InvalidDataException("Missing embedded audio")));
            track["asset"] = local;
        }
        return song.ToJsonString();
    }

    public void Save(string path, string json, bool replace = true)
    {
        var song = JsonNode.Parse(json) ?? throw new InvalidDataException("Empty score");
        JsonObject audio = new();
        foreach (var track in Sources(song))
        {
            string id = track["asset"]!.GetValue<string>();
            if (!audio.ContainsKey(id)) audio[id] = Read(id);
        }
        Text(path, new JsonObject { ["song"] = song, ["audio"] = audio }.ToJsonString(), replace);
    }
}
