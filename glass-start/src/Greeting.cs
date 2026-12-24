using System.Runtime.InteropServices;
namespace GlassStart;

/// Who is being welcomed: "Welcome," and the name of the Windows account, unless the settings have other words. The voice only says "Welcome".
/// OwnVoice in the settings plays intro.wav and bye.wav instead, for a recording with a name in it. --hello: other people on a PC where one person has the whole program.
static class Greeting {
    static readonly string[] args = Environment.GetCommandLineArgs();
    public static bool Guest => args.Contains("--hello");
    public static string Text => Guest || string.IsNullOrWhiteSpace(Library.P.WelcomeText) ? "Welcome,|" + Name() : Library.P.WelcomeText;
    public static string Bye => "Goodbye,|" + Text.Split('|')[^1];
    public static string Sound(string name) => System.IO.Path.Combine(Library.Home, !Guest && Library.P.OwnVoice ? name + ".wav" : name + "-other.wav");
    /// The full name of the account, or else the account name with a capital. --as Name is for test pictures.
    public static string Name() {
        int i = Array.IndexOf(args, "--as"); if (i > 0 && i + 1 < args.Length) return Clean(args[i + 1], "");
        string full = ""; if (NetUserGetInfo(Environment.UserDomainName == Environment.MachineName ? null : Environment.UserDomainName, Environment.UserName, 10, out var p) == 0) try { full = Marshal.PtrToStructure<Info10>(p).Full; } finally { NetApiBufferFree(p); }
        return Clean(full, Environment.UserName);
    }
    public static string Clean(string full, string account) {
        var s = (string.IsNullOrWhiteSpace(full) ? account : full).Replace("|", "").Trim(); return s == "" ? "Friend" : string.Join(" ", s.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(x => char.ToUpper(x[0]) + x[1..]));
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct Info10 { public string Name, Comment, UserComment, Full; }
    [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetUserGetInfo(string server, string user, int level, out IntPtr p);
    [DllImport("netapi32.dll")] static extern int NetApiBufferFree(IntPtr p);
}
