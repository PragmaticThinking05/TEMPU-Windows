using Tempu;
internal static class Program
{
    [STAThread] static int Main(string[] args) => args is ["--smoke"] ? Studio.Run(["smoke"], true) : Studio.Run(null);
}

