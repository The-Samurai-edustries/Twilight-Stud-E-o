using System.Text.Json;

namespace TwilightStudEo;

// Package work, no window: a project file per package, the tested Project code does the rest.
static class Package
{
    public static string WorkDir => Path.Combine(Program.S.Home, "packages");

    public static List<string> ModFolders() => !Directory.Exists(Program.S.ModsDir) ? new() :
        Directory.GetDirectories(Program.S.ModsDir).Where(d => File.Exists(Path.Combine(d, "mod.yml")))
            .Select(Path.GetFileName).OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList();

    // our own packages are skipped as inputs, so a package never swallows an older copy of itself
    public static bool IsOurPackage(string folder) => Project.Marked(Path.Combine(Program.S.ModsDir, folder));

    public static string Safe(string s) => string.Concat(s.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_')).Trim();

    public static Project Open(string name, IList<string> modsTopFirst)
    {
        if (modsTopFirst.Count == 0) throw new Stop("Tick at least one mod.");
        Directory.CreateDirectory(WorkDir);
        var file = Path.Combine(WorkDir, Safe(name) + ".json");
        File.WriteAllText(file, JsonSerializer.Serialize(new { title = name, mods = modsTopFirst.Select(m => Path.Combine(Program.S.ModsDir, m)).ToArray() }));
        return new Project(file);
    }

    // Copy a built package into OpenKH as its own mod. Never touches any other mod or the tick list.
    public static string PutInOpenKh(string built, string name)
    {
        var dst = Path.Combine(Program.S.ModsDir, "Twilight Stud-E-o " + Safe(name));
        Vanilla.BackupLists("before package");
        if (Directory.Exists(dst))
        {
            if (!Project.Marked(dst)) throw new Stop(dst + " already exists and isn't one of ours. Pick another name.");
            Directory.Delete(dst, true);
        }
        foreach (var f in Directory.GetFiles(built, "*", SearchOption.AllDirectories))
        {
            var t = Path.Combine(dst, Path.GetRelativePath(built, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t);
        }
        return dst;
    }
}
