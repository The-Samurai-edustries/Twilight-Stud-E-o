using System.Security.Cryptography;
using System.Text.Json;

namespace TwilightStudEo;

// The vanilla switch. Facts (checked 2026-12-13): Panacea (DBGHELP.dll in the game folder) loads `<openkh>/mod/kh2`, the
// folder OpenKH's Build writes; OpenKH's game patching is off, so the game's own files are untouched.
// Going vanilla = rename `mod/kh2` to a parked name (instant, nothing deleted). Back = rename it back.
// A fresh Build in OpenKH writes a new `mod/kh2`, which turns mods on again.
// The co-op mod (checked 2026-12-24) is not an OpenKH mod: its loader is `dinput8.dll` in the game folder, which the game loads
// by itself and which then loads `kh2coop_core.dll`. Vanilla renames only that loader; settings, core and logs stay put.
static class Vanilla
{
    public static string ModKh2 => Path.Combine(Program.S.OpenKh, "mod", "kh2");
    public static string Parked => Path.Combine(Program.S.OpenKh, "mod", "kh2-parked-by-twilight-stud-e-o");
    static string Fingerprints => Path.Combine(Program.S.Home, "backups", "game-fingerprint.json");
    public static string LogFile => Path.Combine(Program.S.Home, "backups", "switch-log.txt");

    // Co-op on or off by itself, mods left alone.
    public static string SetCoop(bool on)
    {
        if (Cartridge.Running(Cartridge.GameExe)) throw new Stop("Close KH2 first: the game is running.");
        if (on == CoopOn) return CoopNote;
        if (on) File.Move(CoopParkedFile, CoopLoader);
        else
        {
            if (CoopParked) throw new Stop("There is already a parked co-op loader. Move " + CoopParkedFile + " away yourself first.");
            File.Move(CoopLoader, CoopParkedFile);
        }
        Log("co-op " + (on ? "on" : "parked"));
        return CoopNote;
    }

    static int Count(string d) => Directory.Exists(d) ? Directory.EnumerateFiles(d, "*", SearchOption.AllDirectories).Count() : 0;
    public static int ActiveFiles => Count(ModKh2);
    public static int ParkedFiles => Count(Parked);
    public static bool IsVanilla => ActiveFiles == 0 && !CoopOn;

    // Co-op loader. Only ours counts: another mod's dinput8.dll (no kh2coop_core.dll beside it) is never touched.
    static string InGame(string f) { var g = GamePath(); return g == "" ? null : Path.Combine(g, f); }
    static string CoopLoader => InGame("dinput8.dll");
    static string CoopParkedFile => InGame("dinput8.dll.parked-by-twilight-stud-e-o");
    static bool HasCoop => File.Exists(InGame("kh2coop_core.dll"));
    public static bool CoopOn => HasCoop && File.Exists(CoopLoader);
    public static bool CoopParked => File.Exists(CoopParkedFile);
    public static bool CanGoBack => (ParkedFiles > 0 && ActiveFiles == 0) || (CoopParked && !File.Exists(CoopLoader));
    public static string CoopNote => CoopOn ? "Co-op mod: on." : CoopParked ? "Co-op mod: parked." : "Co-op mod: not installed.";

    public static void Log(string s)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(LogFile));
        File.AppendAllText(LogFile, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + s + Environment.NewLine);
    }

    // Backup of the small OpenKH files that say what is ticked, before anything changes.
    public static string BackupLists(string why)
    {
        var stem = Path.Combine(Program.S.Home, "backups", DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + " " + why);
        var d = stem; for (int n = 2; Directory.Exists(d); n++) d = stem + " (" + n + ")";
        Directory.CreateDirectory(d);
        foreach (var f in new[] { "mods-KH2.txt", "mods-manager.yml", "collection-mods-KH2.json" })
        {
            var src = Path.Combine(Program.S.OpenKh, f);
            if (File.Exists(src)) File.Copy(src, Path.Combine(d, f));
        }
        var ini = Path.Combine(GamePath(), "kh2coop.ini");
        if (GamePath() != "" && File.Exists(ini)) File.Copy(ini, Path.Combine(d, "kh2coop.ini"));
        // keep the newest 30
        var all = Directory.GetDirectories(Path.Combine(Program.S.Home, "backups")).OrderByDescending(x => Directory.GetCreationTimeUtc(x)).Skip(30);
        foreach (var old in all) try { Directory.Delete(old, true); } catch { }
        return d;
    }

    public static string GoVanilla()
    {
        if (IsVanilla) return "Already vanilla: no OpenKH mods and no co-op mod load.";
        bool mods = ActiveFiles > 0, coop = CoopOn;
        if (mods && Directory.Exists(Parked)) throw new Stop("There is already a parked set of mods. Use \"Back to modded\" first, or delete " + Parked + " yourself.");
        BackupLists("before vanilla");
        if (coop && CoopParked) throw new Stop("There is already a parked co-op loader. A newer co-op build was installed since, so move " + CoopParkedFile + " away yourself first.");
        if (coop) File.Move(CoopLoader, CoopParkedFile);
        try { if (mods) Directory.Move(ModKh2, Parked); }
        catch { if (coop) File.Move(CoopParkedFile, CoopLoader); throw; }   // both or neither
        Log($"vanilla: parked {(mods ? ParkedFiles : 0)} files, co-op {(coop ? "parked" : "was not on")}");
        return $"Vanilla. {(mods ? ParkedFiles : 0)} modded files{(coop ? " and the co-op mod" : "")} are parked (nothing deleted). Start KH2 normally.";
    }

    public static string BackToModded()
    {
        bool mods = Directory.Exists(Parked), coop = CoopParked;
        if (!mods && !coop) throw new Stop("Nothing is parked. To turn mods on, tick them in OpenKH and Build.");
        // Each half stands alone: a newer OpenKH build must not keep the co-op mod parked, and the other way round.
        bool newerMods = mods && ActiveFiles > 0, newerCoop = coop && File.Exists(CoopLoader);
        var kept = new List<string>();
        if (newerMods) kept.Add("OpenKH has built new mods since you went vanilla, so the parked set is older. Kept both; the new build is the one in use.");
        if (newerCoop) kept.Add("A newer co-op build was installed since you went vanilla. Kept both; the new one is in use.");
        if (coop && !newerCoop) File.Move(CoopParkedFile, CoopLoader);
        if (mods && !newerMods)
        {
            if (Directory.Exists(ModKh2)) Directory.Delete(ModKh2, true);   // only ever an empty folder here
            Directory.Move(Parked, ModKh2);
        }
        Log($"modded: {ActiveFiles} files in place, co-op {(CoopOn ? "on" : "off")}" + (kept.Count > 0 ? " (kept an older parked part)" : ""));
        if (kept.Count > 0) throw new Stop(string.Join(" ", kept) + (CoopOn ? " Co-op mod: on." : ""));
        return $"Modded again: {ActiveFiles} files back in place." + (CoopOn ? " Co-op mod: on." : "");
    }

    // Game files: fingerprint the small index files (.hed) and the sizes of the big ones, and compare with the first look.
    static Dictionary<string, string> TakeFingerprint()
    {
        var img = Path.Combine(GamePath(), "Image");
        var r = new Dictionary<string, string>();
        if (!Directory.Exists(img)) return r;
        foreach (var f in Directory.GetFiles(img, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".hed") || f.EndsWith(".pkg")).OrderBy(f => f))
            r[Path.GetRelativePath(img, f)] = f.EndsWith(".hed") ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(f)))[..16] : new FileInfo(f).Length.ToString();
        return r;
    }

    public static string GamePath()
    {
        try
        {
            foreach (var l in File.ReadAllLines(Path.Combine(Program.S.OpenKh, "mods-manager.yml")))
                if (l.StartsWith("pcReleaseLocation:")) return l.Substring(18).Trim();
        }
        catch { }
        return "";
    }

    public static string CheckGame()
    {
        var now = TakeFingerprint();
        if (now.Count == 0) return "Couldn't find the game's files.";
        if (!File.Exists(Fingerprints))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Fingerprints));
            File.WriteAllText(Fingerprints, JsonSerializer.Serialize(now, new JsonSerializerOptions { WriteIndented = true }));
            return $"Game files: first look, {now.Count} files remembered. Later checks compare against this.";
        }
        var then = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Fingerprints));
        var diff = now.Keys.Union(then.Keys).Where(k => !now.TryGetValue(k, out var a) || !then.TryGetValue(k, out var b) || a != b).ToList();
        return diff.Count == 0 ? $"Game files: unchanged ({now.Count} files)."
            : $"Game files CHANGED since the first look: {string.Join(", ", diff.Take(4))}. A game update does this too. If mods patched them, Steam's \"Verify integrity of game files\" puts them back.";
    }

    // Lua: LuaBackend.toml lists KH2 script folders; count the .lua files that really exist there.
    public static string LuaNote()
    {
        try
        {
            var t = File.ReadAllText(Path.Combine(GamePath(), "LuaBackend.toml"));
            var kh2 = t.IndexOf("[kh2]"); if (kh2 < 0) return "Lua: no KH2 section in LuaBackend.toml.";
            var next = t.IndexOf("\n[", kh2 + 1); var sec = t.Substring(kh2, (next < 0 ? t.Length : next) - kh2);
            var docs = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "KINGDOM HEARTS HD 1.5+2.5 ReMIX");
            int files = 0, folders = 0;
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(sec, "path\\s*=\\s*\"([^\"]+)\"\\s*,\\s*relative\\s*=\\s*(true|false)"))
            {
                var d = m.Groups[2].Value == "true" ? Path.Combine(docs, m.Groups[1].Value) : m.Groups[1].Value;
                if (Directory.Exists(d)) { folders++; files += Directory.GetFiles(d, "*.lua", SearchOption.AllDirectories).Length; }
            }
            return files == 0 ? "Lua: no KH2 Lua scripts are in the folders LuaBackend reads, so none run."
                : $"Lua: {files} KH2 Lua script(s) in {folders} folder(s) LuaBackend reads. The switch doesn't touch them.";
        }
        catch { return "Lua: LuaBackend isn't set up."; }
    }
}
