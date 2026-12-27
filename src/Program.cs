using System.Runtime.Loader;
using System.Text.Json;

namespace TwilightStudEo;

class Link { public string Name = "", What = "", Folder = "", Launch = ""; }

class Settings      // studio-settings.json, beside the app folder
{
    public string OpenKh = "";             // OpenKH's folder; empty = look for it
    public Dictionary<string, string> Partners = new();   // Swap-E, Station Mast-E-r: the exe, when it isn't unzipped next to the studio
    public List<Link> Links = new();       // your own extra buttons in the menu: a program or a folder
    public List<string> MyNames = new();   // names you use as originalAuthor: friend zips don't ask about those mods
    public List<string> NeverShare = new();// words: a mod that mentions one never goes in a friend zip
    public string BusyFile = "", BusyNote = "";           // while this file exists, saves are left alone (a program that sets your real save aside)
    public bool? CheckDaily;               // look for newer versions once a day? null = not asked yet
    public string PackageName = "Twilight Stud-E-o package";
    public List<string> Order = new();     // mod folder names, top wins
    public List<string> Ticked = new();
    public static string Dir => AppContext.BaseDirectory;
    static string FilePath => Path.Combine(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Dir)), "studio-settings.json");
    static readonly JsonSerializerOptions O = new() { IncludeFields = true, WriteIndented = true };
    public static Settings Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<Settings>(File.ReadAllText(FilePath), O) : new(); } catch { return new(); }
    }
    public void Save() { try { File.WriteAllText(FilePath, JsonSerializer.Serialize(this, O)); } catch { } }
    public string Apps => Setup.AppsOf(OpenKh);
    public string ModsDir => Path.Combine(OpenKh, "mods", "kh2");
    public string Home => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(Dir));   // the studio folder (app\..)
}

static class Program
{
    public static Settings S;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    static int BuildTo(string dst, string[] mods)   // no mods named = the ticked ones; the log goes beside the folder
    {
        var log = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dst)) + ".log";
        try
        {
            if (Directory.Exists(dst) && Directory.EnumerateFileSystemEntries(dst).Any()) throw new Stop(dst + " isn't empty.");
            var on = mods.Length > 0 ? mods.ToList() : Cartridge.Ticked(); var r = Cartridge.BuildTo(dst, on);
            File.WriteAllLines(log, new[] { $"{on.Count} mod(s), {r.Files} files, {r.Took.TotalSeconds:0.00} s, {r.Warnings.Count} warning(s)" }.Concat(on).Concat(r.Warnings)); return r.Warnings.Count;
        }
        catch (Exception e) { File.WriteAllText(log, "STOPPED: " + e.Message); return 1; }
    }
    [STAThread]
    static void Main(string[] args)
    {
        S = Settings.Load();
        if (!Setup.Good(S.OpenKh) && Setup.Find() is { Length: > 0 } found) { S.OpenKh = found; S.Save(); }
        if (S.OpenKh != "") S.OpenKh = Path.GetFullPath(S.OpenKh);
        var apps = S.Apps;   // the real OpenKH's programs, also while the self-test points S.OpenKh at a fake folder
        AssemblyLoadContext.Default.Resolving += (c, n) =>
        {
            var f = Path.Combine(apps, n.Name + ".dll");
            return File.Exists(f) ? c.LoadFromAssemblyPath(Path.GetFullPath(f)) : null;
        };
        AssemblyLoadContext.Default.ResolvingUnmanagedDll += (_, n) =>      // git, for mods from GitHub
        {
            var f = Path.Combine(apps, "runtimes", "win-x64", "native", n.EndsWith(".dll") ? n : n + ".dll");
            return File.Exists(f) ? System.Runtime.InteropServices.NativeLibrary.Load(Path.GetFullPath(f)) : 0;
        };
        if (args.Length > 0 && args[0] == "--selftest") { Environment.Exit(SelfTest.Run()); return; }
        if (args.Length > 1 && args[0] == "--build-to") { Environment.Exit(BuildTo(args[1], args[2..])); return; }   // the ticked mods, into any folder
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
