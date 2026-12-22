using Tempu;
using System.Text.Json;
internal static class Program
{
    [STAThread] static int Main(string[] args)
    {
        Console.OutputEncoding = new System.Text.UTF8Encoding(false);
        Console.InputEncoding = new System.Text.UTF8Encoding(false);
        try {
            if (args is ["sing", var score, var output])
            {
                var python = Environment.GetEnvironmentVariable("TEMPU_VOCAL_PYTHON") ??
                    Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                        "TEMPU.Windows", "Vocals", "venv", "Scripts", "python.exe");
                if (!File.Exists(python)) throw new FileNotFoundException("Run scripts/setup-vocals.ps1 first.");
                var start = new System.Diagnostics.ProcessStartInfo(python) { UseShellExecute = false };
                start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory,"Python","sing.py"));
                start.ArgumentList.Add(score);
                start.ArgumentList.Add(output);
                using var process = System.Diagnostics.Process.Start(start) ?? throw new Exception("Cannot start singer.");
                process.WaitForExit();
                return process.ExitCode;
            }
            if (args is ["codex","status"]) return Studio.CodexStatus();
            return Studio.Run(args);
        }
        catch (Exception ex)
        {
            Console.WriteLine(JsonSerializer.Serialize(new { ok = false, error = ex.Message }));
            return ex is ArgumentException ? 2 : 1;
        }
    }
}
