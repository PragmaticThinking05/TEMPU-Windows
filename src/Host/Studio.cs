using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Tempu;

public static class Studio
{
    static readonly string Home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TEMPU.Windows");
    const string Origin = "https://tempu.local/index.html";

    public static int CodexStatus()
    {
        Agents.CheckLogin().GetAwaiter().GetResult();
        Console.WriteLine(JsonSerializer.Serialize(new { ok=true, result=new { authenticated=true, executable=Agents.Codex } }));
        return 0;
    }

    public static int Run(string[]? args, bool visibleTest = false)
    {
        Application.EnableVisualStyles();
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        bool cli = args != null;
        var data = cli ? Directory.CreateTempSubdirectory("tempu-").FullName : Directory.CreateDirectory(Home).FullName;
        try
        {
            using var form = new Form { Text = "TEMPU for Windows", Width = 1440, Height = 940,
                MinimumSize = new Size(960,640), StartPosition = FormStartPosition.CenterScreen,
                BackColor = Color.FromArgb(24,23,30), ShowInTaskbar = !cli || visibleTest, Opacity = cli && !visibleTest ? 0 : 1 };
            using var view = new WebView2 { Dock = DockStyle.Fill };
            form.Controls.Add(view);
            var projects = new Projects(data);
            using var link = new StudioLink(data,projects);
            using var job = args?.FirstOrDefault()=="codex" ? new CodexJob(args,projects) : null;
            var service = new Bridge(form, projects, args, link, job);
            int code = 1;
            bool done = false;
            void End(string? error, object? result = null)
            {
                if (done) return;
                done = true;
                code = error == null ? 0 : 1;
                if (visibleTest && error == null && result is JsonElement report && !report.GetProperty("playback").GetBoolean()) code = 1;
                if (cli) Console.WriteLine(JsonSerializer.Serialize(new { ok = code == 0, result, error }));
                else if (error != null) MessageBox.Show(form, error, "TEMPU startup");
                form.BeginInvoke(form.Close);
            }
            using var timeout = new System.Windows.Forms.Timer { Interval = job!=null ? 900000 : cli ? 300000 : 45000 };
            timeout.Tick += (_,_) => End("WebView2 timed out. Check the Evergreen runtime and session.");
            form.Shown += async (_,_) =>
            {
                try
                {
                    if (cli && !visibleTest) form.Hide();
                    timeout.Start();
                    var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Home, cli ? "Renderer" : "Editor"), new CoreWebView2EnvironmentOptions("--autoplay-policy=no-user-gesture-required"));
                    await view.EnsureCoreWebView2Async(env);
                    var web = view.CoreWebView2;
                    web.Settings.AreHostObjectsAllowed = false;
                    web.Settings.AreDefaultContextMenusEnabled = false;
                    web.Settings.AreBrowserAcceleratorKeysEnabled = false;
                    web.SetVirtualHostNameToFolderMapping("tempu.local", Path.Combine(AppContext.BaseDirectory, "Web"), CoreWebView2HostResourceAccessKind.Deny);
                    web.NavigationStarting += (_,e) => e.Cancel = e.Uri != Origin;
                    web.NewWindowRequested += (_,e) => e.Handled = true;
                    web.PermissionRequested += (_,e) => e.State = CoreWebView2PermissionState.Deny;
                    web.ProcessFailed += (_,e) => End("WebView2 " + e.ProcessFailedKind);
                    web.NavigationCompleted += (_,e) => { if (!e.IsSuccess) End(e.WebErrorStatus.ToString()); };
                    web.WebMessageReceived += async (_,e) =>
                    {
                        if (done || e.Source != Origin) return;
                        try
                        {
                            using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                            var msg = doc.RootElement;
                            int id = msg.GetProperty("id").GetInt32();
                            string op = msg.GetProperty("op").GetString()!;
                            if (op == "ready") { timeout.Stop(); code = 0; return; }
                            if (op == "fatal") { End(msg.GetProperty("value").ToString()); return; }
                            if (op == "complete" && cli) { End(null, msg.GetProperty("value")); return; }
                            object? result = null;
                            string? error = null;
                            try
                            {
                                // WebView2 disallows nested modal loops inside an event callback.
                                await Task.Yield();
                                result = await service.Dispatch(op, msg);
                            }
                            catch (Exception ex) { error = ex.Message; Log(op + " " + error); }
                            if (!done && !view.IsDisposed) web.PostWebMessageAsJson(JsonSerializer.Serialize(new { id, result, error }));
                        }
                        catch (Exception ex) { if (!done && !view.IsDisposed) End(ex.Message); }
                    };
                    await web.AddScriptToExecuteOnDocumentCreatedAsync("window.windowsJob=" + JsonSerializer.Serialize(service.Job) + ";window.reviewBuild=true;");
                    web.Navigate(Origin);
                }
                catch (Exception ex) { End(ex.Message); }
            };
            Application.Run(form);
            return code;
        }
        finally { if (cli) Directory.Delete(data, true); }
    }

    static void Log(string message)
    {
        try { File.AppendAllText(Path.Combine(Home, "host.log"), $"{DateTime.UtcNow:o} {message}\n"); }
        catch (IOException) { }
    }
}
