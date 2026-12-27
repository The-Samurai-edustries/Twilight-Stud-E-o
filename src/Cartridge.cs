using System.Diagnostics;
using System.Text;
using System.Text.Json;
using OpenKh.Patcher;

namespace TwilightStudEo;

// OpenKH as a cartridge: the studio runs OpenKH's own patcher, so its window never has to open.
// Copied step for step from OpenKH release2-1816 (ModsService.RunPatcherAsync and MainViewModel.RunGame, read 2026-12-24):
//   ticked mods live in `mods-KH2.txt`, one per line, top wins; Build empties `mod/kh2`, patches from the bottom mod up,
//   then writes `patch-package-map.txt`; Run starts the KH2 exe in the game folder. Panacea loads `mod/kh2`.
// Different on purpose: we build in a side folder and swap it in only when it worked, and we check every copied file,
// because the patcher silently skips a file when copying it fails (it swallows IOException).
class NeedsGameFiles : Stop { public NeedsGameFiles(string m) : base(m) { } }

static class Cartridge
{
    public record Result(int Files, List<string> Warnings, TimeSpan Took);
    public const string GameExe = "KINGDOM HEARTS II FINAL MIX";

    static string TickFile => Path.Combine(Program.S.OpenKh, "mods-KH2.txt");
    static string Side => Path.Combine(Program.S.OpenKh, "mod", "kh2-building-by-twilight-stud-e-o");
    static string Old => Path.Combine(Program.S.OpenKh, "mod", "kh2-old-by-twilight-stud-e-o");
    public static string DirOf(string mod) => Path.Combine(Program.S.ModsDir, mod);

    public static string Setting(string key)
    {
        try
        {
            foreach (var l in File.ReadAllLines(Path.Combine(Program.S.OpenKh, "mods-manager.yml")))
                if (l.StartsWith(key + ":")) return l[(key.Length + 1)..].Trim().Trim('\'', '"');
        }
        catch { }
        return "";
    }

    // Same names OpenKH uses: "Folder", or "Author/Repo" for a mod installed from GitHub.
    public static List<string> AllMods()
    {
        var r = new List<string>();
        if (!Directory.Exists(Program.S.ModsDir)) return r;
        foreach (var d in Directory.GetDirectories(Program.S.ModsDir))
        {
            var a = Path.GetFileName(d);
            foreach (var s in Directory.GetDirectories(d)) if (File.Exists(Path.Combine(s, "mod.yml"))) r.Add(a + "/" + Path.GetFileName(s));
            if (File.Exists(Path.Combine(d, "mod.yml"))) r.Add(a);
        }
        return r.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static List<string> Ticked()
    {
        var all = AllMods();
        return File.Exists(TickFile) ? File.ReadAllLines(TickFile).Where(all.Contains).Distinct().ToList() : new();
    }

    public static Metadata Read(string mod)
    {
        try { using var s = File.OpenRead(Path.Combine(DirOf(mod), "mod.yml")); return Metadata.Read(s); }
        catch (Exception e) { throw new Stop($"Can't read {mod}: {e.Message}"); }
    }

    public static IEnumerable<string> Targets(AssetFile a) =>
        new[] { a.Name }.Concat((a.Multi ?? new()).Select(m => m.Name)).Where(n => !string.IsNullOrEmpty(n)).Select(n => n.Replace('\\', '/').ToLowerInvariant());

    // Files two ticked mods both change, by pair (higher mod first).
    public static List<(string Winner, string Loser, int Files)> Shared(IList<string> topFirst)
    {
        var sets = topFirst.Select(m => (m, t: (Read(m).Assets ?? new()).SelectMany(Targets).ToHashSet())).ToList();
        var r = new List<(string, string, int)>();
        for (int i = 0; i < sets.Count; i++) for (int j = i + 1; j < sets.Count; j++)
        { int n = sets[i].t.Count(sets[j].t.Contains); if (n > 0) r.Add((sets[i].m, sets[j].m, n)); }
        return r;
    }

    public static bool Running(string exe) => Process.GetProcessesByName(exe).Length > 0;

    static void Guard()
    {
        if (Setting("gameEdition") != "2") throw new Stop("OpenKH isn't set up for the PC version, so the studio can't build for it.");
        if (Setting("compiledModPath") != "" || Setting("installedModsPath") != "") throw new Stop("OpenKH uses its own mods folder on this PC. The studio only knows the normal place, so build in OpenKH.");
    }

    // Build into any folder. Touches nothing else.
    public static Result BuildTo(string dst, IList<string> topFirst)
    {
        Guard();
        var clock = Stopwatch.StartNew();
        var metas = topFirst.Select(m => (mod: m, meta: Read(m))).ToList();   // read all first: a broken mod stops us before any work
        var optional = new Dictionary<string, Dictionary<string, bool>>();
        var oj = Path.Combine(Program.S.OpenKh, "collection-mods-KH2.json");
        if (File.Exists(oj)) optional = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, bool>>>(File.ReadAllText(oj)) ?? optional;
        var original = Path.Combine(Setting("extractedGameDataPath"), "kh2");
        var language = Setting("pcReleaseLanguage") is var l && l == "" ? "en" : l;
        var warnings = new List<string>();
        void Listen(long ms, string tag, string msg) { if (tag != "INF") lock (warnings) warnings.Add(msg.Trim()); }

        Directory.CreateDirectory(dst);
        var map = new System.Collections.Concurrent.ConcurrentDictionary<string, string>();
        OpenKh.Common.Log.OnLogDispatch += Listen;
        try
        {
            foreach (var (mod, meta) in metas.AsEnumerable().Reverse())
                try { new PatcherProcessor().Patch(original, dst, meta, DirOf(mod), 2, false, map, "kh2", language, false, optional.GetValueOrDefault(mod) ?? new()); }
                catch (Exception e) { throw new Stop($"{mod} didn't build: {(e.InnerException ?? e).Message}"); }
        }
        finally { OpenKh.Common.Log.OnLogDispatch -= Listen; }
        File.WriteAllLines(Path.Combine(dst, "patch-package-map.txt"), map.Select(e => e.Key + " $$$$ " + e.Value));

        CheckCopies(dst, metas, warnings);
        return new(Directory.EnumerateFiles(dst, "*", SearchOption.AllDirectories).Count(), warnings.Distinct().ToList(), clock.Elapsed);
    }

    // Every plain copied file must be there and match the highest mod that has it.
    static void CheckCopies(string dst, List<(string mod, Metadata meta)> topFirst, List<string> warnings)
    {
        var seen = new HashSet<string>(); var jobs = new List<(string mod, string src, string dst, string name)>();
        foreach (var (mod, meta) in topFirst)
        {
            var mine = new Dictionary<string, (AssetFile a, string name)>();
            foreach (var a in meta.Assets ?? new()) foreach (var n in new[] { a.Name }.Concat((a.Multi ?? new()).Select(x => x.Name)).Where(n => !string.IsNullOrEmpty(n)))
                mine[n.Replace('\\', '/').ToLowerInvariant()] = (a, n);
            foreach (var (key, (a, n)) in mine)
            {
                bool applies = (a.Game == null || a.Game == "kh2") && !a.CollectionOptional && !a.Required && (a.Platform == null || a.Platform is "both" or "pc");
                if (!applies) { seen.Add(key); continue; }   // can't tell who wins this one: leave it unchecked
                if (!seen.Add(key)) continue;
                if (a.Method != "copy" || a.Source == null || a.Source.Count == 0 || a.Source[0].Type == "internal") continue;
                jobs.Add((mod, Path.Combine(DirOf(mod), a.Source[0].Name), Path.Combine(dst, n), n));
            }
        }
        Parallel.ForEach(jobs, new ParallelOptions { MaxDegreeOfParallelism = 4 }, j =>
        {
            string bad = !File.Exists(j.src) ? "is missing from the mod" : !File.Exists(j.dst) ? "was not copied" : !Same(j.src, j.dst) ? "came out different" : null;
            if (bad != null) lock (warnings) warnings.Add($"{j.name} ({j.mod}) {bad}");
        });
    }

    static bool Same(string a, string b)
    {
        using var x = File.OpenRead(a); using var y = File.OpenRead(b);
        if (x.Length != y.Length) return false;
        var p = new byte[1 << 16]; var q = new byte[1 << 16];
        for (int n; (n = x.ReadAtLeast(p, p.Length, false)) > 0;)
            if (y.ReadAtLeast(q.AsSpan(0, n), n, false) != n || !p.AsSpan(0, n).SequenceEqual(q.AsSpan(0, n))) return false;
        return true;
    }

    static void Wipe(string d) { if (Directory.Exists(d)) Directory.Delete(d, true); }

    // The real thing: build aside, swap in, save the ticks where OpenKH keeps them.
    // Some mods edit original game files; if those were never extracted the patcher skips them. OpenKH says nothing; we ask first (likeOpenKh = go on).
    public static Result Build(IList<string> topFirst, bool likeOpenKh = false, int p2Look = -1)
    {
        if (Running(GameExe)) throw new Stop("Close KH2 first: the game is running.");
        if (Running("OpenKh.Tools.ModsManager")) throw new Stop("Close OpenKH first, so the two don't overwrite each other's ticks.");
        Wipe(Side);
        Result r;
        try { r = BuildTo(Side, topFirst); } catch { try { Wipe(Side); } catch { } throw; }
        var game = r.Warnings.Where(w => w.Contains("check your game extraction")).ToList();
        if (game.Count == r.Warnings.Count && game.Count > 0 && !likeOpenKh)
        {
            Wipe(Side);
            throw new NeedsGameFiles($"{game.Count} original KH2 file(s) these mods edit aren't extracted on this PC, so those parts would be left out.");
        }
        if (r.Warnings.Count > game.Count)
        {
            Wipe(Side);
            throw new Stop($"Not built, your mods are as they were. {r.Warnings.Count - game.Count} problem(s): " + string.Join("; ", r.Warnings.Except(game).Take(2)));
        }
        Vanilla.BackupLists("before build");
        Wipe(Old);
        bool had = Directory.Exists(Vanilla.ModKh2);
        if (had) Directory.Move(Vanilla.ModKh2, Old);
        try { Directory.Move(Side, Vanilla.ModKh2); }
        catch { if (had) Directory.Move(Old, Vanilla.ModKh2); throw; }
        File.WriteAllLines(TickFile, topFirst, new UTF8Encoding(false));
        var p2 = p2Look < 0 ? "" : Cast.SetPlayer2(topFirst, p2Look);   // the co-op mod's settings that belong to Player 2's pick
        // Older builds are only built copies (OpenKH deletes them on Build too). The mods themselves are never touched.
        try { Wipe(Old); Wipe(Vanilla.Parked); } catch { }
        Vanilla.Log($"build: {topFirst.Count} mod(s), {r.Files} files: {string.Join(" | ", topFirst)}" + (p2 == "" ? "" : "; Player 2: " + p2));
        return r;
    }

    // Start KH2 the way OpenKH does on Steam: its exe, from the game folder.
    public static void Play()
    {
        if (Running(GameExe)) throw new Stop("KH2 is already running.");
        if (Setting("pcVersion") != "Steam") throw new Stop("The studio can only start the Steam version. Start KH2 yourself.");
        if (!Running("steam")) throw new Stop("Start Steam first, then press Play again.");
        var exe = Path.Combine(Vanilla.GamePath(), GameExe + ".exe");
        if (!File.Exists(exe)) throw new Stop("Can't find " + exe);
        Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true });
    }
}
