using System.Diagnostics;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;

namespace Tempu;

static class Agents
{
    const string Model = "qwen3:8b";
    static readonly HttpClient Local = new(new HttpClientHandler { UseProxy=false, AllowAutoRedirect=false })
    {
        BaseAddress = new Uri("http://127.0.0.1:11434/api/"),
        MaxResponseContentBufferSize = 4194304, Timeout = TimeSpan.FromMinutes(5)
    };

    public static string? Codex => CodexLocator.Find();
    public static Task<string> CheckLogin() => Exec(null);

    static async Task<bool> Ready()
    {
        try
        {
            using var limit = new CancellationTokenSource(2500);
            using var reply = await Local.PostAsJsonAsync("show", new { model=Model }, limit.Token);
            if (!reply.IsSuccessStatusCode) return false;
            var data = await reply.Content.ReadFromJsonAsync<JsonElement>(limit.Token);
            return !data.TryGetProperty("remote_host",out _) && !data.TryGetProperty("remote_model",out _)
                && data.GetProperty("details").GetProperty("family").GetString()=="qwen3"
                && data.GetProperty("details").GetProperty("format").GetString()=="gguf";
        }
        catch (Exception) { return false; }
    }

    public static async Task<object> Status()
    {
        var local = await Ready();
        return new { local, localAuth=local, codex=Codex!=null, claude=false, listener=false, musicModels=Analysis.HasModels, split=Analysis.HasSeparator };
    }

    public static async Task<bool> Auth()
    {
        try { await Exec(null); return true; }
        catch (Exception) { return false; }
    }

    public static async Task<string> Ask(string provider, string prompt, string model="default", string effort="", Dictionary<string,long>? usage=null)
    {
        if (provider=="codex") return await Exec(prompt,model,effort,usage);
        if (provider!="local" || !await Ready()) throw new InvalidOperationException("Start Ollama with a local qwen3:8b model.");
        using var response = await Local.PostAsJsonAsync("chat", new {
            model=Model, stream=false, think=false, format="json",
            options=new { num_ctx=16384, num_predict=4096, temperature=0.25 },
            messages=new[] { new { role="system", content="Return one JSON music plan following the supplied schema." },
                new { role="user", content=prompt } }
        });
        response.EnsureSuccessStatusCode();
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        if (!body.GetProperty("done").GetBoolean() || body.TryGetProperty("done_reason", out var reason) && reason.ToString()=="length")
            throw new InvalidDataException("Incomplete model response. Try a shorter section.");
        return body.GetProperty("message").GetProperty("content").GetString()!;
    }

    static async Task<string> Exec(string? prompt, string model="default", string effort="", Dictionary<string,long>? usage=null)
    {
        var exe = Codex ?? throw new FileNotFoundException("Set TEMPU_CODEX_EXE to an absolute codex.exe path or put it on PATH, then run codex login.");
        var work = Directory.CreateTempSubdirectory("tempu-agent-");
        try
        {
            var info = new ProcessStartInfo(exe) { WorkingDirectory=work.FullName, UseShellExecute=false,
                CreateNoWindow=true, RedirectStandardInput=true, RedirectStandardOutput=true, RedirectStandardError=true,
                StandardInputEncoding=new System.Text.UTF8Encoding(false), StandardOutputEncoding=System.Text.Encoding.UTF8 };
            string[] args = prompt==null ? ["login","status"] :
                ["exec","--ignore-user-config","--ignore-rules","--ephemeral","--skip-git-repo-check",
                "--sandbox","read-only","--disable","shell_tool","--disable","multi_agent","-c","web_search=\"disabled\"",
                "--json","--output-last-message","reply.txt","-"];
            foreach (var arg in args)
            {
                if (arg=="-")
                {
                    if (model!="default")
                    {
                        if (!System.Text.RegularExpressions.Regex.IsMatch(model,@"\A[a-zA-Z0-9][a-zA-Z0-9._:-]{0,95}\z"))
                            throw new ArgumentException("Invalid Codex model ID");
                        info.ArgumentList.Add("--model");
                        info.ArgumentList.Add(model);
                    }
                    if (effort!="")
                    {
                        if (effort is not ("low" or "medium" or "high" or "xhigh"))
                            throw new ArgumentException("Invalid Codex effort");
                        info.ArgumentList.Add("-c");
                        info.ArgumentList.Add($"model_reasoning_effort=\"{effort}\"");
                    }
                }
                info.ArgumentList.Add(arg);
            }
            using var p = Process.Start(info)!;
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(prompt==null?10:300));
            using var cancel = limit.Token.Register(()=> { try { if (!p.HasExited) p.Kill(true); } catch (InvalidOperationException) {} });
            var stdout = p.StandardOutput.ReadToEndAsync();
            var stderr = p.StandardError.ReadToEndAsync();
            if (prompt!=null) await p.StandardInput.WriteAsync(prompt);
            p.StandardInput.Close();
            await Task.WhenAll(stdout,stderr,p.WaitForExitAsync());
            if (limit.IsCancellationRequested) throw new TimeoutException("Codex timed out.");
            if (p.ExitCode!=0)
            {
                // Do not forward raw stderr, which may include account or project details.
                var log=(await stderr+await stdout).ToLowerInvariant();
                string hint = prompt==null || log.Contains("unauthorized") || log.Contains("not logged in")
                    ? "Codex needs a fresh sign-in. Run codex login, then retry tempu codex status."
                    : log.Contains("usage limit") || log.Contains("quota") || log.Contains("429")
                    ? "Codex usage limit reached. Check account availability."
                    : log.Contains("unexpected argument") || log.Contains("unknown feature")
                    ? "Check the installed Codex version and exec flags."
                    : "Check network, Codex authentication and model availability.";
                throw new InvalidOperationException($"Codex exited {p.ExitCode}. {hint}");
            }
            if (usage!=null)
            {
                foreach (var line in (await stdout).Split('\n',StringSplitOptions.RemoveEmptyEntries))
                {
                    try
                    {
                        using var doc=JsonDocument.Parse(line);
                        var ev=doc.RootElement;
                        if (!ev.TryGetProperty("usage",out var counts) || counts.ValueKind!=JsonValueKind.Object) continue;
                        foreach (string key in new[]{"input","output","cached_input","reasoning_output"})
                            if (counts.TryGetProperty(key+"_tokens",out var field) && field.TryGetInt64(out var n))
                                usage[key.Split('_')[0]]=n;
                    }
                    catch (JsonException) { /* Only consume JSONL usage metadata. */ }
                }
            }
            if (prompt!=null && !File.Exists(Path.Combine(work.FullName,"reply.txt")))
                throw new InvalidDataException("Codex returned no final answer.");
            return prompt==null ? "" : await File.ReadAllTextAsync(Path.Combine(work.FullName,"reply.txt"));
        }
        finally { work.Delete(true); }
    }
}
