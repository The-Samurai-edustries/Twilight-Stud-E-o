using System.Text.Json;
using OpenKh.Patcher;

class Mod
{
    public string Id, Dir; public Metadata Meta;
}

class Clash
{
    public string Target, Kind, Note, Today; public List<string> Mods = new(); public bool NeedsPick;
}

class Project
{
    public string FilePath, Title; public List<Mod> Mods = new();   // top (winner) first
    public Dictionary<string, string> Picks = new(StringComparer.OrdinalIgnoreCase);
    public List<string> Warnings = new();
    static readonly HashSet<string> Containers = new(StringComparer.OrdinalIgnoreCase) { "binarc", "bar", "bbsarc" };
    static readonly HashSet<string> Known = new(StringComparer.OrdinalIgnoreCase) { "copy", "binarc", "bar", "bbsarc", "imd", "imgd",
        "imz", "imgz", "fac", "kh2msg", "areadatascript", "kh1ardresource", "bdscript", "spawnpoint", "listpatch", "synthpatch" };
    public string PicksPath => Path.ChangeExtension(FilePath, ".picks.json");

    public Project(string file)
    {
        FilePath = Path.GetFullPath(file);
        var j = JsonDocument.Parse(File.ReadAllText(FilePath)).RootElement;
        Title = j.GetProperty("title").GetString();
        foreach (var m in j.GetProperty("mods").EnumerateArray())
        {
            var dir = Path.GetFullPath(m.GetString(), Path.GetDirectoryName(FilePath));
            var yml = Path.Combine(dir, "mod.yml");
            if (!File.Exists(yml)) throw new Stop("no mod.yml in " + dir);
            Metadata meta;
            using (var s = File.OpenRead(yml))
                try { meta = Metadata.Read(s); } catch (Exception e) { throw new Stop($"can't read {yml}: {e.Message}"); }
            var id = Path.GetFileName(dir.TrimEnd('/', '\\'));
            if (Mods.Any(x => x.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) throw new Stop("two mods are named " + id);
            if (meta.Game != null && !meta.Game.Equals("kh2", StringComparison.OrdinalIgnoreCase)) throw new Stop($"{id} is for {meta.Game}, not kh2");
            if (meta.IsCollection) throw new Stop(id + " is a collection; not understood yet");
            meta.Assets ??= new();
            var mod = new Mod { Id = id, Dir = dir, Meta = meta };
            foreach (var x in meta.Assets) Check(mod, x);
            Mods.Add(mod);
        }
        if (File.Exists(PicksPath))
            Picks = new(JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(PicksPath)), StringComparer.OrdinalIgnoreCase);
    }

    void Check(Mod m, AssetFile x)
    {
        if (x.CollectionOptional) throw new Stop($"{m.Id}: {x.Name} is an optional part; not understood yet");
        if (x.Method != null && !Known.Contains(x.Method)) throw new Stop($"{m.Id}: {x.Name} uses the unknown method '{x.Method}'");
        Walk(m, x, (p) => { });
    }

    static string Norm(string s) => s.Replace('\\', '/').ToLowerInvariant();
    static IEnumerable<string> Targets(AssetFile x) =>
        new[] { x.Name }.Concat((x.Multi ?? new()).Select(q => q.Name).Where(n => !string.IsNullOrEmpty(n)));

    // Visit every source that is a file path (inside containers the first level names parts, not files).
    void Walk(Mod m, AssetFile x, Action<AssetFile> onPath)
    {
        foreach (var s in x.Source ?? new())
        {
            if (Containers.Contains(x.Method ?? "copy")) { if (s.Method != null && !Known.Contains(s.Method)) throw new Stop($"{m.Id}: {x.Name} part uses unknown method '{s.Method}'"); Walk(m, s, onPath); continue; }
            if (s.Source != null && s.Source.Count > 0) Walk(m, s, onPath);
            if (string.IsNullOrEmpty(s.Name)) continue;
            var full = Path.GetFullPath(Path.Combine(m.Dir, s.Name));
            if (!full.StartsWith(Path.GetFullPath(m.Dir) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new Stop($"{m.Id}: {s.Name} points outside its own folder");
            if (File.Exists(full)) onPath(s);
            else if (string.Equals(s.Type, "internal", StringComparison.OrdinalIgnoreCase)) { }
            else throw new Stop($"{m.Id}: source file missing or not understood: {s.Name} (for {x.Name})");
        }
    }

    // Parts an entry touches: "*" is the whole file.
    static List<string> Parts(AssetFile x) => Containers.Contains(x.Method ?? "copy")
        ? (x.Source ?? new()).Select(s => PartKey(s)).ToList() : new() { "*" };
    static string PartKey(AssetFile s) => string.IsNullOrEmpty(s.Name) ? "#" + s.Index : (s.Name + ":" + s.Type).ToLowerInvariant();
    static bool Hit(string a, string b) => a == "*" || b == "*" || a == b || a[0] == '#' || b[0] == '#';

    public List<Clash> Scan()
    {
        var by = new Dictionary<string, List<(Mod m, AssetFile x)>>();
        foreach (var m in Mods) foreach (var x in m.Meta.Assets) foreach (var t in Targets(x))
        { if (!by.TryGetValue(Norm(t), out var l)) by[Norm(t)] = l = new(); l.Add((m, x)); }
        var res = new List<Clash>();
        foreach (var (t, l) in by.OrderBy(k => k.Key, StringComparer.Ordinal))
        {
            var ids = l.Select(z => z.m.Id).Distinct().ToList();
            if (ids.Count < 2) continue;
            bool hit = false, whole = false, part = false, other = false;
            foreach (var a in l) foreach (var b in l)
                if (a.m != b.m) foreach (var p in Parts(a.x)) foreach (var q in Parts(b.x)) if (Hit(p, q)) hit = true;
            foreach (var a in l)
            {
                var meth = (a.x.Method ?? "copy").ToLowerInvariant();
                if (meth == "copy") whole = true; else if (Containers.Contains(meth)) part = true; else other = true;
            }
            var c = new Clash { Target = t, Mods = ids, Today = ids[0], NeedsPick = hit };
            if (!hit) { c.Kind = "Different parts"; c.Note = "Can combine. Model and textures often belong together, so look in-game."; }
            else if (whole && part) { c.Kind = "Whole file and parts"; c.Note = WholePart(l); }
            else if (other) { c.Kind = "Special edit"; c.Note = "The studio can't see inside these edits. If kept in OpenKH's order, both run and the top one goes last."; }
            else if (whole) { c.Kind = "Same file"; c.Note = "Only one can be in the game."; }
            else { c.Kind = "Same part"; c.Note = "Only one can be used for that part."; }
            if (t.StartsWith("scripts/") || t.EndsWith(".lua") || t.StartsWith("dlls/")) c.Note += " Scripts can also fight in ways no file check can see.";
            res.Add(c);
        }
        return res;
    }

    string WholePart(List<(Mod m, AssetFile x)> l)
    {
        var top = l[0];
        return (top.x.Method ?? "copy").Equals("copy", StringComparison.OrdinalIgnoreCase)
            ? $"{top.m.Id} is on top and replaces the whole file, so the others' parts are lost."
            : $"{top.m.Id} is on top and changes parts of the file that a lower mod replaced.";
    }

    public void PrintScan()
    {
        var cs = Scan();
        foreach (var g in cs.GroupBy(c => (c.Kind, string.Join(" + ", c.Mods))))
            Console.WriteLine($"{g.Key.Kind}: {g.Count()} file(s)  [{g.Key.Item2}]  today: {g.First().Today}  e.g. {g.First().Target}");
        Console.WriteLine($"{Mods.Count} mods, {cs.Count} shared files, {cs.Count(c => c.NeedsPick)} need a pick, {Picks.Count} picked");
    }

    static AssetFile Clone(AssetFile x)
    {
        var y = new AssetFile();
        foreach (var p in typeof(AssetFile).GetProperties().Where(p => p.CanRead && p.CanWrite)) p.SetValue(y, p.GetValue(x));
        y.Source = x.Source?.Select(Clone).ToList();
        y.Multi = x.Multi?.Select(q => new Multi { Name = q.Name }).ToList();
        return y;
    }

    public Metadata Combined(bool today, out List<(string from, string to)> files)
    {
        var clashes = Scan().ToDictionary(c => c.Target);
        var open = clashes.Values.Where(c => c.NeedsPick && !Picks.ContainsKey(c.Target)).ToList();
        if (open.Count > 0 && !today) throw new Stop($"{open.Count} clash(es) have no pick yet, e.g. {open[0].Target}");
        foreach (var p in Picks) if (clashes.TryGetValue(Norm(p.Key), out var c) && !c.Mods.Contains(p.Value)) throw new Stop($"{p.Key}: picked mod '{p.Value}' isn't part of that clash");
        var outp = new Metadata { Title = Title, OriginalAuthor = "combined: " + string.Join(", ", Mods.Select(m => m.Meta.OriginalAuthor ?? m.Id)),
            Description = "Made by Twilight Stud-E-o from: " + string.Join(", ", Mods.Select(m => m.Meta.Title ?? m.Id)) + ". Private: don't share.", Game = "kh2", Assets = new() };
        files = new();
        var deps = Mods.SelectMany(m => m.Meta.Dependencies ?? new()).ToList();
        if (deps.Count > 0) { outp.Dependencies = deps; Warnings.Add("some mods list other mods they need; copied into the combined mod"); }
        // OpenKH runs one mod's entries in parallel, in no fixed order. So every game file may appear only ONCE in the
        // combined mod: collect the edits per file (lowest mod first), then fold them into one entry.
        var order = new List<string>(); var ops = new Dictionary<string, List<(Mod m, AssetFile a, int id)>>(); int id = 0;
        for (int i = Mods.Count - 1; i >= 0; i--)
        {
            var m = Mods[i]; var pre = "m" + i.ToString("00") + "/";
            foreach (var src in m.Meta.Assets)
            {
                id++;
                foreach (var t in Targets(src))
                {
                    var n = Norm(t); var a = Clone(src); a.Name = t; a.Multi = null;
                    if (Picks.TryGetValue(n, out var win) && win != m.Id && clashes.ContainsKey(n))
                    {
                        var w = Mods.First(z => z.Id == win).Meta.Assets.Where(z => Targets(z).Any(q => Norm(q) == n)).SelectMany(Parts).ToList();
                        if (Parts(a).Contains("*")) { if (w.Count > 0) continue; }
                        else { a.Source.RemoveAll(s => w.Any(q => Hit(q, PartKey(s)))); if (a.Source.Count == 0) continue; }
                    }
                    var f = files;
                    Walk(m, a, s => { f.Add((Path.Combine(m.Dir, s.Name), pre + s.Name.Replace('\\', '/'))); s.Name = pre + s.Name.Replace('\\', '/'); });
                    if (!ops.TryGetValue(n, out var l)) { ops[n] = l = new(); order.Add(n); }
                    if (l.Any(z => z.m == m && z.id == id)) continue;   // the same entry lists this file twice
                    l.Add((m, a, id));
                }
            }
        }
        var done = new Dictionary<string, AssetFile>();
        foreach (var n in order)
        {
            var l = ops[n]; var e = Fold(n, l);
            var key = string.Join("+", l.Select(z => z.id)) + "|" + string.Join("|", (e.Source ?? new()).Select(z => z.Name + PartKey(z) + string.Join(",", (z.Source ?? new()).Select(y => y.Name))));
            if (done.TryGetValue(key, out var g)) (g.Multi ??= new()).Add(new Multi { Name = e.Name });
            else { done[key] = e; outp.Assets.Add(e); }
        }
        return outp;
    }

    // Several mods' edits of one file, lowest first -> one entry. Stops when it can't be done safely.
    AssetFile Fold(string n, List<(Mod m, AssetFile a, int id)> l)
    {
        static string M(AssetFile x) => (x.Method ?? "copy").ToLowerInvariant();
        var last = l.FindLastIndex(z => M(z.a) == "copy");   // a whole-file copy wipes everything before it
        if (last > 0)
        {
            if (l.Take(last).Any(z => z.m == l[last].m)) Warnings.Add($"{l[last].m.Id} lists {n} more than once; kept its last copy");
            l = l.Skip(last).ToList();
        }
        if (l.Count == 1) return l[0].a;
        string[] mods = l.Select(z => z.m.Id).Distinct().ToArray(); var m0 = M(l[0].a);
        if (m0 is not ("binarc" or "bar") || l.Any(z => M(z.a) is not ("binarc" or "bar")))
            throw new Stop($"{n}: {string.Join(" and ", mods)} edit it in ways the studio can't safely put in one mod. Pick one mod for this file.");
        var r = l[0].a;
        foreach (var z in l.Skip(1))
        {
            foreach (var pi in typeof(AssetFile).GetProperties().Where(q => q.Name is not ("Name" or "Source" or "Multi" or "Method")))
                if (!Equals(pi.GetValue(r), pi.GetValue(z.a))) throw new Stop($"{n}: {string.Join(" and ", mods)} use different settings ({pi.Name}). Pick one mod for this file.");
            foreach (var s in z.a.Source)
            {
                var k = PartKey(s); var old = r.Source.FindIndex(q => Hit(PartKey(q), k));
                if (old >= 0 && (k[0] == '#' || PartKey(r.Source[old]) != k || M(s) != "copy"))
                    throw new Stop($"{n}: {string.Join(" and ", mods)} edit the same part in ways the studio can't put in one mod. Pick one mod for this file.");
                if (old >= 0) r.Source.RemoveAt(old);
                r.Source.Add(s);
            }
        }
        return r;
    }

    // The studio's sign on its own packages (the second name is from before it was called Twilight Stud-E-o).
    public const string Marker = "made-by-twilight-stud-e-o.txt";
    public static bool Marked(string dir) => File.Exists(Path.Combine(dir, Marker)) || File.Exists(Path.Combine(dir, "made-by-kingdom-e.txt"));

    public string Build(bool today)
    {
        var dir = Path.Combine(Path.GetDirectoryName(FilePath), "build", string.Concat(Title.Select(c => char.IsLetterOrDigit(c) || c is ' ' or '-' ? c : '_')));
        var meta = Combined(today, out var files);
        if (Directory.Exists(dir))
        {
            if (!Marked(dir)) throw new Stop(dir + " exists and wasn't made by the studio");
            Directory.Delete(dir, true);
        }
        Directory.CreateDirectory(dir);
        foreach (var (from, to) in files.Distinct())
        {
            var d = Path.Combine(dir, to); Directory.CreateDirectory(Path.GetDirectoryName(d));
            File.Copy(from, d, true);
        }
        using (var s = File.Create(Path.Combine(dir, "mod.yml"))) meta.Write(s);
        File.WriteAllText(Path.Combine(dir, Marker), "From (top first):\r\n" + string.Join("\r\n", Mods.Select(m => m.Id)) + "\r\nPicks: " + Picks.Count + "\r\n");
        foreach (var w in Warnings.Distinct()) Console.WriteLine("note: " + w);
        return dir;
    }

    public void SavePicks(Dictionary<string, string> p)
    {
        Picks = new(p, StringComparer.OrdinalIgnoreCase);
        File.WriteAllText(PicksPath, JsonSerializer.Serialize(p, new JsonSerializerOptions { WriteIndented = true }));
    }
}
