using System.Runtime.InteropServices;
using System.Text;

namespace Tempu;

static class CodexLocator
{
    // Explorer launches may not inherit the Codex desktop terminal's PATH.
    const string Family = "OpenAI.Codex_2p2nqsd0c76g0";
    const int InsufficientBuffer = 122;

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackagesByPackageFamily(string family, ref uint count, IntPtr names,
        ref uint length, IntPtr buffer);

    [DllImport("kernel32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
    static extern int GetPackagePathByFullName(string name, ref uint length, StringBuilder? buffer);

    public static string? Find()
    {
        var configured = Environment.GetEnvironmentVariable("TEMPU_CODEX_EXE");
        if (!string.IsNullOrWhiteSpace(configured))
            return Path.IsPathFullyQualified(configured) && File.Exists(configured) ? configured : null;
        foreach (var directory in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (!Path.IsPathFullyQualified(directory)) continue;
            var exe=Path.Combine(directory,"codex.exe");
            if (File.Exists(exe)) return exe;
        }
        uint count=0,length=0;
        if (GetPackagesByPackageFamily(Family,ref count,IntPtr.Zero,ref length,IntPtr.Zero)!=InsufficientBuffer)
            return null;
        var names=Marshal.AllocHGlobal(checked((int)count*IntPtr.Size));
        var memory=Marshal.AllocHGlobal(checked((int)length*2));
        try
        {
            if (GetPackagesByPackageFamily(Family,ref count,names,ref length,memory)!=0) return null;
            for (int i=0;i<count;i++)
            {
                string? name=Marshal.PtrToStringUni(Marshal.ReadIntPtr(names,i*IntPtr.Size));
                uint size=0;
                if (name==null || GetPackagePathByFullName(name,ref size,null)!=InsufficientBuffer) continue;
                var path=new StringBuilder((int)size);
                if (GetPackagePathByFullName(name,ref size,path)!=0) continue;
                var exe=Path.Combine(path.ToString(),"app","resources","codex.exe");
                if (File.Exists(exe)) return exe;
            }
            return null;
        }
        finally { Marshal.FreeHGlobal(names); Marshal.FreeHGlobal(memory); }
    }
}
