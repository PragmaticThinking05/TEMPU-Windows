using System.Diagnostics;

namespace Tempu;

static class Analysis
{
    static string? Python(string feature)
    {
        string? path=Environment.GetEnvironmentVariable("TEMPU_"+feature+"_PYTHON");
        return path!=null && Path.IsPathFullyQualified(path) && File.Exists(path) ? path : null;
    }
    public static bool HasModels => Python("TASTE")!=null;
    public static bool HasSeparator => Python("SPLIT")!=null;

    static async Task<string> Run(string feature,string script,string directory,params string[] args)
    {
        var info=new ProcessStartInfo(Python(feature) ?? throw new InvalidOperationException($"Configure TEMPU_{feature}_PYTHON first."))
        {
            UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=directory,
            RedirectStandardOutput=true, RedirectStandardError=true
        };
        info.ArgumentList.Add("-I");
        info.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"Python",script));
        foreach (var arg in args) info.ArgumentList.Add(arg);
        using var p=Process.Start(info)!;
        var output=p.StandardOutput.ReadToEndAsync();
        var error=p.StandardError.ReadToEndAsync();
        using var timeout=new CancellationTokenSource(TimeSpan.FromMinutes(feature=="TASTE"?3:20));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException) { p.Kill(true); await p.WaitForExitAsync(); throw new TimeoutException(script+" timed out"); }
        if (p.ExitCode!=0)
        {
            var last=(await error).Trim().Split('\n').Last();
            throw new InvalidOperationException(script+" failed. "+last[..Math.Min(200,last.Length)]);
        }
        return await output;
    }

    public static async Task<string> Analyze(string mix,string part)
    {
        var work=Directory.CreateTempSubdirectory("tempu-analysis-");
        try
        {
            var files=new List<string>();
            foreach (var data in new[]{mix,part}.Where(s=>s.Length>0))
            {
                if (data.Length>2000000) throw new InvalidDataException("Excerpt too large");
                string file=Path.Combine(work.FullName,files.Count+".wav");
                Projects.Write(file,Projects.Wave(Convert.FromBase64String(data)));
                files.Add(file);
            }
            var reply=await Run("TASTE","taste.py",work.FullName,files.ToArray());
            const string marker="TEMPU_AUDIO ";
            return reply.Split('\n').LastOrDefault(s=>s.StartsWith(marker,StringComparison.Ordinal))?[marker.Length..]
                ?? throw new InvalidDataException("No model evidence returned");
        }
        finally { work.Delete(true); }
    }

    public static async Task<object> Split(Projects projects,string id)
    {
        var work=Directory.CreateTempSubdirectory("tempu-split-");
        try
        {
            string input=Path.Combine(work.FullName,"input.wav");
            Projects.Write(input,Convert.FromBase64String(projects.Read(id)));
            await Run("SPLIT","separate.py",work.FullName,input,work.FullName);
            return new[]{"Drums","Bass","Other","Vocals"}.Select(name=>new {
                name,asset=projects.Import(File.ReadAllBytes(Path.Combine(work.FullName,name+".wav")))
            }).ToArray();
        }
        finally { work.Delete(true); }
    }
}

