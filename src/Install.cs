using System.Diagnostics;
using System.IO.Compression;
using System.Text.RegularExpressions;
using OpenKh.Patcher;

namespace TwilightStudEo;

// Installing, updating and removing mods without OpenKH's window. The result is the same as OpenKH's own install
// (ModsService.InstallMod, release2-1816, read 2026-12-27): a folder in `mods/kh2`, or `mods/kh2/<author>/<mod>` as a git copy
// for one from GitHub, so OpenKH can still update or remove it.
// Different on purpose:
//   - Look first: everything is unpacked beside the mods folder and read, and only moved in after a yes.
//   - A zip with a folder around the mod, or with several mods, works too (OpenKH wants mod.yml at the very top).
//   - A path in a zip that points outside the mod's folder is refused (OpenKH would write it).
//   - Nothing is deleted: a replaced or removed mod goes to `removed-by-twilight-stud-e-o` and can be put back.
static class Install
{
    public class Found
    {
        public string Name, Title, Author, About, Kind;   // Name = the folder in mods/kh2 ("author/mod" from GitHub)
        public string Dir;                                // where it waits; null for GitHub until it is fetched
        public string Url, Branch;                        // GitHub only
        public int Files; public long Bytes;
        public List<string> Notes = new(), Warnings = new();
        public bool Replaces;
    }
    public record Mine(string Name, string Title, string Author, bool FromGitHub, bool Ticked);
    public record Gone(string Folder, string Name, DateTime When);

    public static string Waiting => Path.Combine(Program.S.OpenKh, "installing-by-twilight-stud-e-o");
    public static string Removed => Path.Combine(Program.S.OpenKh, "removed-by-twilight-stud-e-o");
    static readonly string[] Programs = { ".exe", ".dll", ".bat", ".cmd", ".ps1", ".vbs", ".js", ".scr", ".msi", ".com", ".lnk" };

    static void Wipe(string d)
    {
        if (!Directory.Exists(d)) return;
        foreach (var f in Directory.GetFiles(d, "*", SearchOption.AllDirectories)) { var a = File.GetAttributes(f); if (a.HasFlag(FileAttributes.ReadOnly)) File.SetAttributes(f, a & ~FileAttributes.ReadOnly); }   // git's own files
        Directory.Delete(d, true);
    }
    public static void Cancel() { try { Wipe(Waiting); } catch { } }
    static string NewWaiting() { Wipe(Waiting); Directory.CreateDirectory(Waiting); return Waiting; }

    static string CleanName(string n)
    {
        n = Regex.Replace(n.Trim(), @"\s*\(\d+\)$", "");              // "mod (1)": the browser's second download
        n = Regex.Replace(n, @"[<>:""/\\|?*\x00-\x1f]", "_").Trim(' ', '.');
        return n == "" ? "New mod" : n;
    }

    // ---------- Look ----------
    public static List<Found> LookAt(string path)
    {
        if (Directory.Exists(path)) return FromFolder(path, CleanName(Path.GetFileName(Path.TrimEndingDirectorySeparator(path))), "folder", copy: true);
        if (!File.Exists(path)) throw new Stop("Can't find " + path);
        return Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".zip" => FromZip(path),
            ".kh2pcpatch" => new() { FromPatch(path, Path.Combine(NewWaiting(), "0"), CleanName(Path.GetFileNameWithoutExtension(path))) },
            ".7z" or ".rar" => FromSevenZip(path),
            ".kh1pcpatch" or ".bbspcpatch" or ".compcpatch" or ".dddpcpatch" => throw new Stop("That patch is for another Kingdom Hearts. The studio only installs KH2 mods so far."),
            ".lua" => throw new Stop("That's a loose script. Install it in OpenKH, it knows where scripts go."),
            var e => throw new Stop($"I don't know what to do with a {(e == "" ? "file like that" : e + " file")}. A mod is a zip, a kh2pcpatch, a rar or 7z, or a folder."),
        };
    }

    static void Room(long bytes)
    {
        long free = new DriveInfo(Path.GetPathRoot(Path.GetFullPath(Program.S.OpenKh))).AvailableFreeSpace;
        if (free < bytes + (500L << 20)) throw new Stop($"Not enough room: this needs {Size(bytes)} and the drive has {Size(free)} left.");
    }
    public static string Size(long b) => b >= 1L << 30 ? $"{b / (double)(1L << 30):0.0} GB" : b >= 1 << 20 ? $"{b >> 20} MB" : $"{Math.Max(1, b >> 10)} KB";

    // The place of a zip entry inside dir, or a stop if its path leads out of it.
    static string Inside(string dir, string entry)
    {
        var rel = entry.Replace('\\', '/'); var root = Path.GetFullPath(dir) + Path.DirectorySeparatorChar;
        if (rel.StartsWith('/') || rel.Contains(':') || rel.Split('/').Contains("..")) throw new Stop("This zip tries to write files outside its own folder, so I won't open it: " + entry);
        var full = Path.GetFullPath(Path.Combine(dir, rel));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : throw new Stop("This zip tries to write files outside its own folder, so I won't open it: " + entry);
    }

    static List<Found> FromZip(string path)
    {
        ZipArchive z;
        try { z = ZipFile.OpenRead(path); } catch (Exception e) { throw new Stop("Can't open that zip: " + e.Message); }
        using (z)
        {
            var files = z.Entries.Where(e => e.Name != "").ToList();
            Room(files.Sum(e => e.Length));
            string N(ZipArchiveEntry e) => e.FullName.Replace('\\', '/');
            var w = NewWaiting(); var name = CleanName(Path.GetFileNameWithoutExtension(path));
            if (!files.Any(e => N(e).Split('/').Last().Equals("mod.yml", StringComparison.OrdinalIgnoreCase)))
            {
                var patches = files.Where(e => N(e).EndsWith(".kh2pcpatch", StringComparison.OrdinalIgnoreCase)).ToList();
                if (patches.Count == 0) throw new Stop("There's no mod in that zip (no mod.yml and no kh2pcpatch).");
                return patches.Select((e, i) =>
                {
                    var tmp = Path.Combine(w, "patch" + i + ".zip"); e.ExtractToFile(tmp);
                    try { return FromPatch(tmp, Path.Combine(w, i.ToString()), CleanName(Path.GetFileNameWithoutExtension(e.Name))); } finally { File.Delete(tmp); }
                }).ToList();
            }
            var all = Path.Combine(w, "all");
            foreach (var e in files) { var to = Inside(all, e.FullName); Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true); }
            return FromFolder(all, name, "zip", copy: false);
        }
    }

    static List<Found> FromSevenZip(string path)
    {
        var exe = new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 }.Select(x => Path.Combine(Environment.GetFolderPath(x), "7-Zip", "7z.exe")).FirstOrDefault(File.Exists);
        if (exe == null) throw new Stop("I need 7-Zip for that kind of file. Unpack it yourself, then drop the folder here.");
        var all = Path.Combine(NewWaiting(), "all");
        var p = new ProcessStartInfo(exe) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
        foreach (var a in new[] { "x", "-y", "-bso0", "-bsp0", "-p", "-o" + all, path }) p.ArgumentList.Add(a);   // -p with nothing: a locked file fails instead of asking
        using var r = Process.Start(p); var err = r.StandardError.ReadToEndAsync(); r.StandardOutput.ReadToEnd(); r.WaitForExit();
        if (r.ExitCode != 0) throw new Stop("7-Zip couldn't unpack it" + (err.Result.Contains("password", StringComparison.OrdinalIgnoreCase) ? ": it has a password." : "."));
        var patch = Directory.EnumerateFiles(all, "*.kh2pcpatch", SearchOption.AllDirectories).FirstOrDefault();
        if (patch != null && !Directory.EnumerateFiles(all, "mod.yml", SearchOption.AllDirectories).Any())
            return new() { FromPatch(patch, Path.Combine(Waiting, "0"), CleanName(Path.GetFileNameWithoutExtension(patch))) };
        return FromFolder(all, CleanName(Path.GetFileNameWithoutExtension(path)), "zip", copy: false);
    }

    // Every mod in a folder: the ones whose mod.yml sits highest. "name" is used when that is the folder itself.
    static List<Found> FromFolder(string dir, string name, string kind, bool copy)
    {
        var ymls = Directory.EnumerateFiles(dir, "mod.yml", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(dir, Path.GetDirectoryName(f)))
            .Where(r => !r.Split(Path.DirectorySeparatorChar).Contains(".git")).ToList();
        if (ymls.Count == 0) throw new Stop("There's no mod in there (no mod.yml).");
        int Depth(string r) => r == "." ? 0 : r.Split(Path.DirectorySeparatorChar).Length;
        int top = ymls.Min(Depth); var mods = ymls.Where(r => Depth(r) == top).ToList();
        if (mods.Count > 20) throw new Stop($"There are {mods.Count} mods in there. That looks like a whole mods folder; drop the ones you want.");
        if (copy)
        {
            if (Path.GetFullPath(dir).StartsWith(Path.GetFullPath(Program.S.ModsDir), StringComparison.OrdinalIgnoreCase)) throw new Stop("That one is already in your mods folder.");
            var from = Directory.EnumerateFiles(dir, "*", SearchOption.AllDirectories).ToList(); Room(from.Sum(f => new FileInfo(f).Length));
            var all = Path.Combine(NewWaiting(), "all");
            foreach (var f in from) { var to = Path.Combine(all, Path.GetRelativePath(dir, f)); Directory.CreateDirectory(Path.GetDirectoryName(to)); File.Copy(f, to); }
            dir = all;
        }
        return mods.Select(r =>
        {
            var n = r == "." ? name : CleanName(Path.GetFileName(r));
            n = Regex.Replace(n, "-(main|master)$", "");                     // GitHub's "Download ZIP"
            return Check(new Found { Name = n, Dir = Path.GetFullPath(Path.Combine(dir, r)), Kind = kind });
        }).ToList();
    }

    // A kh2pcpatch is a zip of game files: <package>/original/<file> and <package>/remastered/<file>. It gets a mod.yml, like OpenKH does.
    static Found FromPatch(string path, string dir, string name)
    {
        var meta = new Metadata { Title = name + " (KH2PCPATCH)", Game = "kh2", OriginalAuthor = "Unknown", Description = "Made from a kh2pcpatch file by Twilight Stud-E-o.", Assets = new() };
        ZipArchive z;
        try { z = ZipFile.OpenRead(path); } catch (Exception e) { throw new Stop("Can't open that patch: " + e.Message); }
        using (z)
        {
            var files = z.Entries.Where(e => e.Name != "").ToList(); Room(files.Sum(e => e.Length));
            foreach (var e in files)
            {
                var parts = e.FullName.Replace('\\', '/').Split('/').ToList();
                int at = parts.FindIndex(p => Regex.IsMatch(p, "^kh2_(first|second|third|fourth|fifth|sixth)$", RegexOptions.IgnoreCase));
                if (at < 0 || at + 1 >= parts.Count) continue;      // a readme beside the packages
                var rest = parts.Skip(at + 1).ToList(); if (rest.Count > 1 && rest[0].Equals("original", StringComparison.OrdinalIgnoreCase)) rest.RemoveAt(0);
                var file = string.Join("/", rest); var to = Inside(dir, file);
                Directory.CreateDirectory(Path.GetDirectoryName(to)); e.ExtractToFile(to, true);
                meta.Assets.Add(new AssetFile { Name = file, Method = "copy", Platform = "pc", Package = parts[at].ToLowerInvariant(), Source = new() { new AssetFile { Name = file } } });
            }
        }
        if (meta.Assets.Count == 0) throw new Stop("That patch has no KH2 files in it.");
        File.WriteAllText(Path.Combine(dir, "mod.yml"), meta.ToString());
        return Check(new Found { Name = name, Dir = dir, Kind = "kh2pcpatch" });
    }

    // What you should know before saying yes.
    static Found Check(Found f)
    {
        Metadata m;
        try { using var s = File.OpenRead(Path.Combine(f.Dir, "mod.yml")); m = Metadata.Read(s) ?? new Metadata(); } catch (Exception e) { throw new Stop($"Can't read {f.Name}'s mod.yml: {e.Message}"); }
        Describe(f, m);
        var files = new DirectoryInfo(f.Dir).EnumerateFiles("*", SearchOption.AllDirectories).Where(x => !x.FullName.Contains(Path.DirectorySeparatorChar + ".git" + Path.DirectorySeparatorChar)).ToList();
        f.Files = files.Count; f.Bytes = files.Sum(x => x.Length);
        var odd = files.Where(x => Programs.Contains(x.Extension.ToLowerInvariant())).Select(x => x.Name).ToList(); var lua = files.Where(x => x.Extension.Equals(".lua", StringComparison.OrdinalIgnoreCase)).Select(x => x.Name).ToList();
        if (odd.Count > 0) f.Warnings.Add($"It has {(odd.Count == 1 ? "a program" : odd.Count + " programs")} inside ({string.Join(", ", odd.Take(3))}). The studio never runs them, and you shouldn't unless you trust the maker.");
        if (lua.Count > 0) f.Notes.Add($"It has {(lua.Count == 1 ? "a script" : lua.Count + " scripts")} ({string.Join(", ", lua.Take(3))}), which need LuaBackend.");
        var assets = m.Assets ?? new();
        int missing = assets.Where(a => !a.CollectionOptional && a.Source != null).SelectMany(a => a.Source).Where(s => s.Type != "internal" && !string.IsNullOrEmpty(s.Name)).Count(s => !File.Exists(Path.Combine(f.Dir, s.Name)));
        if (missing > 0) f.Warnings.Add($"{missing} file(s) it wants to use aren't in it, so it may not build.");
        var game = Path.Combine(Cartridge.Setting("extractedGameDataPath"), "kh2");
        int edits = assets.Count(a => a.Method != null && a.Method != "copy" && !string.IsNullOrEmpty(a.Name) && !File.Exists(Path.Combine(game, a.Name)));
        if (edits > 0) f.Warnings.Add($"{edits} part(s) of it change an original KH2 file, and those aren't unpacked on this PC. Those parts would be left out.");
        try
        {
            var mine = assets.SelectMany(Cartridge.Targets).ToHashSet();
            var with = Cartridge.Ticked().Where(t => t != f.Name).Select(t => (t, n: (Cartridge.Read(t).Assets ?? new()).SelectMany(Cartridge.Targets).Distinct().Count(mine.Contains))).Where(x => x.n > 0).ToList();
            if (with.Count > 0) f.Notes.Add("It changes the same files as: " + string.Join(", ", with.Take(3).Select(x => $"{x.t} ({x.n})")) + (with.Count > 3 ? $" and {with.Count - 3} more" : "") + ". The higher one in your list wins.");
        }
        catch (Stop) { }
        return f;
    }

    static readonly Dictionary<string, string> Games = new(StringComparer.OrdinalIgnoreCase) { ["kh1"] = "Kingdom Hearts 1", ["bbs"] = "Birth by Sleep", ["Recom"] = "Re:Chain of Memories", ["kh3d"] = "Dream Drop Distance" };
    static void Describe(Found f, Metadata m)
    {
        if ((m.Title ?? "").Contains("MOD YML ERROR DETECTED")) throw new Stop($"{f.Name}'s mod.yml has a mistake in it, so no program can read it. Tell its maker.");
        if (m.IsCollection) throw new Stop($"{m.Title ?? f.Name} is a collection with parts to choose from. The studio can't do those yet: install it in OpenKH.");
        if (!string.IsNullOrWhiteSpace(m.Game) && !m.Game.Equals("kh2", StringComparison.OrdinalIgnoreCase)) throw new Stop($"{m.Title ?? f.Name} is for {Games.GetValueOrDefault(m.Game, m.Game)}. The studio only installs KH2 mods so far.");
        f.Title = string.IsNullOrWhiteSpace(m.Title) ? f.Name : m.Title.Trim(); f.Author = (m.OriginalAuthor ?? "").Trim(); f.About = (m.Description ?? "").Trim();
        f.Replaces = Directory.Exists(Cartridge.DirOf(f.Name));
        if (f.Replaces) f.Notes.Add("You already have this one. It gets replaced, and the old copy is kept." + (f.Kind == "GitHub" ? " (To only get what's new, pick it on the left and press Update.)" : ""));
        var need = (m.Dependencies ?? new()).Select(d => d.Name).Where(n => !string.IsNullOrWhiteSpace(n) && !Cartridge.AllMods().Any(a => a.Equals(n, StringComparison.OrdinalIgnoreCase))).ToList();
        if (need.Count > 0) f.Warnings.Add("It also needs: " + string.Join(", ", need) + ". You don't have " + (need.Count == 1 ? "that" : "those") + ".");
    }

    // ---------- GitHub ----------
    // "author/mod", "author/mod/branch", or any link to the mod's page. (null, null) = not one of those.
    public static (string Repo, string Branch) ParseRepo(string s)
    {
        s = s.Trim().Trim('<', '>', '"');
        s = Regex.Replace(s, @"^(https?://)?(www\.)?github\.com/", "", RegexOptions.IgnoreCase); s = Regex.Replace(s, @"[?#].*$", "").Trim('/');
        if (s.Contains("://") || s.Contains(' ') || s.Contains('\\')) return (null, null);
        var p = s.Split('/'); if (p.Length < 2) return (null, null);
        p[1] = Regex.Replace(p[1], @"\.git$", "", RegexOptions.IgnoreCase);
        if (!Regex.IsMatch(p[0], @"^[A-Za-z0-9](-?[A-Za-z0-9])*$") || !Regex.IsMatch(p[1], @"^[\w.-]+$") || p[1] is "." or "..") return (null, null);
        var b = p.Length > 3 && p[2] == "tree" ? string.Join("/", p.Skip(3)) : p.Length > 2 && p[2] is not ("tree" or "blob" or "releases" or "issues" or "wiki" or "pulls" or "commits" or "archive" or "actions") ? string.Join("/", p.Skip(2)) : null;
        return (p[0] + "/" + p[1], b);
    }

    // Reads only the mod's mod.yml and its size. Nothing is downloaded yet.
    public static async Task<Found> LookAtGitHub(string text)
    {
        var (repo, branch) = ParseRepo(text);
        if (repo == null) throw new Stop("Type it as author/mod, or paste the mod's GitHub link.");
        string yml; long kb = 0;
        try { yml = await Updates.Text($"https://raw.githubusercontent.com/{repo}/{branch ?? "HEAD"}/mod.yml"); }
        catch (HttpRequestException e) when (e.StatusCode == System.Net.HttpStatusCode.NotFound) { throw new Stop($"No OpenKH mod at github.com/{repo}{(branch == null ? "" : " (branch " + branch + ")")}. It needs a mod.yml at the top. Some makers only give out a zip on their Releases page: download that and drop it here."); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { throw new Stop("Can't reach GitHub right now: " + e.Message); }
        try { kb = (await Updates.Get("repos/" + repo)).GetProperty("size").GetInt64(); } catch { }
        var f = new Found { Name = repo, Kind = "GitHub", Url = "https://github.com/" + repo, Branch = branch, Bytes = kb << 10 };
        using var s = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(yml)); Describe(f, Metadata.Read(s) ?? new Metadata());
        return f;
    }

    public static void Fetch(Found f, Action<string> say)
    {
        if (f.Dir != null) return;
        Room(f.Bytes * 2);
        var dir = Path.Combine(NewWaiting(), "0"); Git.Clone(f.Url, dir, f.Branch, say); f.Dir = dir; f.Notes.Clear(); f.Warnings.Clear(); Check(f);
    }

    // ---------- Put in, update, remove ----------
    static void Free(string why)
    {
        if (Cartridge.Running("OpenKh.Tools.ModsManager")) throw new Stop($"Close OpenKH first, then {why}.");
    }

    static string MoveAway(string mod)
    {
        var to = Path.Combine(Removed, DateTime.Now.ToString("yyyy-MM-dd_HHmmss"), mod.Replace('/', Path.DirectorySeparatorChar));
        for (int i = 2; Directory.Exists(to); i++) to = Path.Combine(Removed, DateTime.Now.ToString("yyyy-MM-dd_HHmmss") + "-" + i, mod.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(to));
        try { Directory.Move(Cartridge.DirOf(mod), to); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { throw new Stop($"Windows is still using {mod}. Close any window that shows its folder and try again."); }
        return to;
    }
    static void DropEmpty(string mod) { var i = mod.IndexOf('/'); if (i > 0) { var d = Path.Combine(Program.S.ModsDir, mod[..i]); if (Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any()) Directory.Delete(d); } }

    public static void PutIn(Found f)
    {
        Free("install it");
        if (f.Dir == null || !File.Exists(Path.Combine(f.Dir, "mod.yml"))) throw new Stop("That mod isn't unpacked any more. Drop it here again.");
        var to = Cartridge.DirOf(f.Name); string old = Directory.Exists(to) ? MoveAway(f.Name) : null;
        try { Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.Move(f.Dir, to); }
        catch (Exception e) { if (old != null && !Directory.Exists(to)) Directory.Move(old, to); throw new Stop("Couldn't put it in, your mods are as they were: " + e.Message); }
        Vanilla.Log($"install: {f.Name} ({f.Kind}, {f.Files} files)" + (old == null ? "" : ", old copy in " + Path.GetFileName(Path.GetDirectoryName(old))));
    }

    public static List<Mine> All()
    {
        var on = Cartridge.Ticked().ToHashSet(); var r = new List<Mine>();
        foreach (var m in Cartridge.AllMods())
            try { var y = Cartridge.Read(m); r.Add(new(m, (y.Title ?? m).Trim(), (y.OriginalAuthor ?? "").Trim(), Directory.Exists(Path.Combine(Cartridge.DirOf(m), ".git")), on.Contains(m))); }
            catch (Stop) { r.Add(new(m, m + " (can't be read)", "", false, on.Contains(m))); }
        return r;
    }

    public static void Remove(string mod) { Free("remove it"); MoveAway(mod); DropEmpty(mod); Vanilla.Log("remove: " + mod + " (kept, can be put back)"); }

    public static List<Gone> Kept()
    {
        var r = new List<Gone>(); if (!Directory.Exists(Removed)) return r;
        foreach (var d in Directory.GetDirectories(Removed))
        {
            if (!DateTime.TryParseExact(Path.GetFileName(d).Split('-').Length > 3 ? Path.GetFileName(d)[..17] : Path.GetFileName(d), "yyyy-MM-dd_HHmmss", null, System.Globalization.DateTimeStyles.None, out var when)) continue;
            foreach (var a in Directory.GetDirectories(d))
                if (File.Exists(Path.Combine(a, "mod.yml"))) r.Add(new(a, Path.GetFileName(a), when));
                else foreach (var b in Directory.GetDirectories(a)) if (File.Exists(Path.Combine(b, "mod.yml"))) r.Add(new(b, Path.GetFileName(a) + "/" + Path.GetFileName(b), when));
        }
        return r.OrderByDescending(x => x.When).ToList();
    }

    public static void PutBack(Gone g)
    {
        Free("put it back"); var to = Cartridge.DirOf(g.Name); if (Directory.Exists(to)) MoveAway(g.Name);
        Directory.CreateDirectory(Path.GetDirectoryName(to)); Directory.Move(g.Folder, to);
        for (var d = Path.GetDirectoryName(g.Folder); d.StartsWith(Removed) && d.Length > Removed.Length && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
        Vanilla.Log("put back: " + g.Name);
    }

    // What is new in a GitHub mod (one line per change, newest first). Only asks, changes nothing in the mod.
    public static List<string> News(string mod, Action<string> say) => Git.News(Cartridge.DirOf(mod), say);
    public static void Update(string mod, Action<string> say)
    {
        Free("update it"); var dir = Cartridge.DirOf(mod);
        if (Git.Changed(dir)) { var keep = MoveAway(mod); CopyAll(keep, dir); }     // files were changed by hand: that copy is kept whole
        Git.Update(dir, say); Vanilla.Log("update: " + mod + " to " + Git.Commit(dir));
    }
    static void CopyAll(string from, string to)
    {
        foreach (var f in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories)) { var t = Path.Combine(to, Path.GetRelativePath(from, f)); Directory.CreateDirectory(Path.GetDirectoryName(t)); File.Copy(f, t, true); }
    }
}
