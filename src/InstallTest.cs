using System.IO.Compression;
using LibGit2Sharp;

namespace TwilightStudEo;

// Part of --selftest: installing, updating and removing mods on a fake OpenKH folder. Nothing is downloaded: "GitHub" is a git folder on this PC.
static class InstallTest
{
    const string Yml = "title: {0}\noriginalAuthor: Someone\ndescription: A test\nassets:\n- name: obj/{0}.bin\n  method: copy\n  source:\n  - name: s.bin\n";

    static string Zip(string path, params (string Name, string Text)[] files)
    {
        File.Delete(path); using var z = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (n, t) in files) { using var w = new StreamWriter(z.CreateEntry(n).Open()); w.Write(t); }
        return path;
    }

    public static void Run(Action<bool, string> Ok)
    {
        var real = Program.S.OpenKh; var root = Path.Combine(Path.GetTempPath(), "twilight-selftest-install"); var fake = Path.Combine(root, "openkh"); var dl = Path.Combine(root, "downloads");
        void Clean() { if (!Directory.Exists(root)) return; foreach (var f in Directory.GetFiles(root, "*", SearchOption.AllDirectories)) File.SetAttributes(f, FileAttributes.Normal); Directory.Delete(root, true); }
        string Y(string n) => string.Format(Yml, n);
        string Refused(Action a) { try { a(); return null; } catch (Stop e) { return e.Message; } }
        try
        {
            Clean(); Directory.CreateDirectory(Path.Combine(fake, "mods", "kh2", "Mine")); Directory.CreateDirectory(dl); Directory.CreateDirectory(Path.Combine(fake, "extracted", "kh2"));
            File.WriteAllText(Path.Combine(fake, "mods", "kh2", "Mine", "mod.yml"), Y("shared")); File.WriteAllText(Path.Combine(fake, "mods", "kh2", "Mine", "s.bin"), "mine");
            File.WriteAllText(Path.Combine(fake, "mods-KH2.txt"), "Mine\n"); File.WriteAllText(Path.Combine(fake, "mods-manager.yml"), "gameEdition: 2\nextractedGameDataPath: " + Path.Combine(fake, "extracted") + "\npcReleaseLanguage: en\n");
            Program.S.OpenKh = fake;
            string At(string mod, string f = "mod.yml") => Path.Combine(fake, "mods", "kh2", mod, f);
            int Waiting() => Directory.Exists(Install.Waiting) ? Directory.GetFileSystemEntries(Install.Waiting).Length : 0;

            var plain = Zip(Path.Combine(dl, "Plain mod (1).zip"), ("mod.yml", Y("plain")), ("s.bin", "one"));
            var f = Install.LookAt(plain);
            Ok(f.Count == 1 && f[0].Name == "Plain mod" && f[0].Title == "plain" && f[0].Author == "Someone" && f[0].Files == 2 && f[0].Warnings.Count == 0 && !File.Exists(At("Plain mod")), "install: a plain zip is read, \"(1)\" is dropped, nothing goes in yet");
            Install.PutIn(f[0]); Install.Cancel();
            Ok(File.ReadAllText(At("Plain mod", "s.bin")) == "one" && Cartridge.AllMods().Contains("Plain mod") && Cartridge.Ticked().SequenceEqual(new[] { "Mine" }) && Waiting() == 0, "install: goes in after the yes, unticked, nothing left behind");

            Zip(plain, ("mod.yml", Y("plain")), ("s.bin", "two")); f = Install.LookAt(plain);
            Ok(f[0].Replaces && f[0].Notes.Any(n => n.Contains("already have")), "install: says you already have it"); Install.PutIn(f[0]);
            var kept = Install.Kept(); Ok(File.ReadAllText(At("Plain mod", "s.bin")) == "two" && kept.Count == 1 && File.ReadAllText(Path.Combine(kept[0].Folder, "s.bin")) == "one", "install: a new version goes in, the old copy is kept");
            Install.PutBack(kept[0]); Ok(File.ReadAllText(At("Plain mod", "s.bin")) == "one" && Install.Kept().Count == 1, "install: and the old one can come back, keeping the new one");

            f = Install.LookAt(Zip(Path.Combine(dl, "x.zip"), ("Cool Mod-main/mod.yml", Y("cool")), ("Cool Mod-main/s.bin", "c"), ("Cool Mod-main/readme.md", "r")));
            Ok(f.Count == 1 && f[0].Name == "Cool Mod", "install: a zip with a folder around the mod (GitHub's Download ZIP)"); Install.PutIn(f[0]); Ok(File.Exists(At("Cool Mod", "s.bin")), "install: and it lands at the right depth");
            f = Install.LookAt(Zip(Path.Combine(dl, "pack.zip"), ("pack/A/mod.yml", Y("a")), ("pack/A/s.bin", "a"), ("pack/B/mod.yml", Y("shared")), ("pack/B/s.bin", "b")));
            Ok(f.Select(x => x.Name).OrderBy(x => x).SequenceEqual(new[] { "A", "B" }) && f.First(x => x.Name == "B").Notes.Any(n => n.Contains("same files as: Mine (1)")), "install: two mods in one zip, and it says which one fights with a ticked mod");
            foreach (var x in f) Install.PutIn(x); Ok(File.Exists(At("A")) && File.Exists(At("B")), "install: both go in");

            foreach (var bad in new[] { "../../evil.txt", "a/../../evil.txt", "C:/evil.txt", "/evil.txt", "..\\evil.txt" })
                Ok(Refused(() => Install.LookAt(Zip(Path.Combine(dl, "evil.zip"), ("mod.yml", Y("evil")), (bad, "x"))))?.Contains("outside") == true, "install: refuses a zip that writes to " + bad);
            Ok(!Directory.EnumerateFiles(root, "evil.txt", SearchOption.AllDirectories).Any(), "install: and no such file was written");
            Ok(Refused(() => Install.LookAt(Zip(Path.Combine(dl, "photos.zip"), ("a.jpg", "x"))))?.Contains("no mod") == true, "install: a zip without a mod is refused");
            Ok(Refused(() => Install.LookAt(Zip(Path.Combine(dl, "kh1.zip"), ("mod.yml", Y("one") + "game: kh1\n"), ("s.bin", "x"))))?.Contains("Kingdom Hearts 1") == true, "install: a KH1 mod is refused by name");
            Ok(Refused(() => Install.LookAt(Zip(Path.Combine(dl, "col.zip"), ("mod.yml", Y("col") + "isCollection: true\n"), ("s.bin", "x"))))?.Contains("collection") == true, "install: a collection goes to OpenKH");
            Ok(Refused(() => Install.LookAt(Zip(Path.Combine(dl, "broken.zip"), ("mod.yml", "title: Oops\nassets:\n- name: [x\n  bad"), ("s.bin", "x"))))?.Contains("mistake") == true, "install: a broken mod.yml is refused");
            File.WriteAllText(Path.Combine(dl, "cut.zip"), "PK not really"); Ok(Refused(() => Install.LookAt(Path.Combine(dl, "cut.zip")))?.Contains("Can't open") == true, "install: a damaged zip is refused");
            f = Install.LookAt(Zip(Path.Combine(dl, "odd.zip"), ("mod.yml", Y("odd") + "- name: 00objentry.bin\n  method: listpatch\n  type: List\n  source:\n  - name: gone.yml\n    type: objentry\n"), ("s.bin", "x"), ("setup.exe", "x"), ("scripts/a.lua", "x")));
            Ok(f[0].Warnings.Any(w => w.Contains("setup.exe")) && f[0].Warnings.Any(w => w.StartsWith("1 file(s)")) && f[0].Warnings.Any(w => w.StartsWith("1 part(s)")) && f[0].Notes.Any(n => n.Contains("a.lua")), "install: warns about a program, a missing file, unpacked game files and scripts");

            (string, string)[] patch = { ("kh2_first/original/obj/p.mdlx", "model"), ("kh2_first/remastered/obj/p.mdlx/-0.dds", "tex"), ("kh2_sixth/original/msg/us/a.bar", "msg"), ("readme.txt", "hi") };
            var kp = Zip(Path.Combine(dl, "My patch.kh2pcpatch"), patch); f = Install.LookAt(kp); Install.PutIn(f[0]);
            var m = Cartridge.Read("My patch"); Ok(m.Assets.Count == 3 && m.Assets.Select(a => a.Package).Distinct().Count() == 2 && File.ReadAllText(At("My patch", "obj/p.mdlx")) == "model" && File.Exists(At("My patch", "remastered/obj/p.mdlx/-0.dds")) && !File.Exists(At("My patch", "readme.txt")), "install: a kh2pcpatch becomes a mod");
            var built = Path.Combine(root, "built"); var r = Cartridge.BuildTo(built, new[] { "My patch", "Plain mod", "Mine" });
            Ok(r.Warnings.Count == 0 && File.ReadAllText(Path.Combine(built, "obj", "p.mdlx")) == "model" && File.Exists(Path.Combine(built, "obj", "plain.bin")) && File.ReadAllText(Path.Combine(built, "obj", "shared.bin")) == "mine", "install: OpenKH's patcher builds the installed mods together");
            using (var z = ZipFile.Open(Path.Combine(dl, "wrapped.zip"), ZipArchiveMode.Create)) z.CreateEntryFromFile(kp, "stuff/Inner.kh2pcpatch");
            f = Install.LookAt(Path.Combine(dl, "wrapped.zip")); Ok(f[0].Name == "Inner" && f[0].Files == 4, "install: a kh2pcpatch inside a zip");
            var folder = Path.Combine(dl, "Folder mod"); Directory.CreateDirectory(folder); File.WriteAllText(Path.Combine(folder, "mod.yml"), Y("folder")); File.WriteAllText(Path.Combine(folder, "s.bin"), "f");
            f = Install.LookAt(folder); Install.PutIn(f[0]); Ok(File.Exists(At("Folder mod", "s.bin")) && File.Exists(Path.Combine(folder, "s.bin")), "install: a folder is copied, yours stays where it is");
            Ok(Refused(() => Install.LookAt(Path.Combine(fake, "mods", "kh2", "Mine")))?.Contains("already in") == true, "install: a folder that is already installed is refused");

            foreach (var (t, repo, br) in new[] { ("Some1/Mod-and-Mod", "Some1/Mod-and-Mod", null), ("https://github.com/A-b/c.d.git", "A-b/c.d", null), ("github.com/a/b/tree/dev/x?tab=readme", "a/b", "dev/x"), ("https://www.github.com/a/b/releases/latest", "a/b", null), ("a/b/beta", "a/b", "beta"),
                (" https://github.com/a/b#readme ", "a/b", (string)null), ("https://example.com/a/b", null, null), ("just words", null, null), ("one", null, null), ("../..", null, null), ("a/..", null, null) })
                Ok(Install.ParseRepo(t) == (repo, br), "install: \"" + t.Trim() + "\" = " + (repo ?? "not a GitHub mod") + (br == null ? "" : ", branch " + br));

            // a GitHub mod, from a git folder on this PC
            var src = Path.Combine(root, "github", "mod"); Repository.Init(src); var me = new Signature("Someone", "someone@example.invalid", DateTimeOffset.Now);
            void Push(string text, string say) { File.WriteAllText(Path.Combine(src, "mod.yml"), Y("git")); File.WriteAllText(Path.Combine(src, "s.bin"), text); using var g = new Repository(src); Commands.Stage(g, "*"); g.Commit(say, me, me); }
            Push("v1", "First");
            var gh = new Install.Found { Name = "Someone/mod", Kind = "GitHub", Url = src }; Install.Fetch(gh, _ => { }); Install.PutIn(gh); Install.Cancel();
            Ok(File.ReadAllText(At("Someone/mod", "s.bin")) == "v1" && Install.All().Any(x => x.Name == "Someone/mod" && x.FromGitHub) && Waiting() == 0, "install: a mod from git, in author/mod like OpenKH");
            Ok(Install.News("Someone/mod", null).Count == 0, "update: nothing new"); Push("v2", "Better hat"); Push("v3", "Even better hat");
            var news = Install.News("Someone/mod", null); Ok(news.Count == 2 && news[0].EndsWith("Even better hat") && File.ReadAllText(At("Someone/mod", "s.bin")) == "v1", "update: lists what is new, changes nothing yet");
            Install.Update("Someone/mod", null); Ok(File.ReadAllText(At("Someone/mod", "s.bin")) == "v3" && Install.News("Someone/mod", null).Count == 0, "update: gets the newest");
            File.WriteAllText(At("Someone/mod", "s.bin"), "my own edit"); Push("v4", "Hat 4"); int before = Install.Kept().Count; Install.Update("Someone/mod", null);
            Ok(File.ReadAllText(At("Someone/mod", "s.bin")) == "v4" && Install.Kept().Count == before + 1 && File.ReadAllText(Path.Combine(Install.Kept().First(k => k.Name == "Someone/mod").Folder, "s.bin")) == "my own edit", "update: files you changed yourself are kept in a copy");
            Install.Remove("Someone/mod"); Ok(!Directory.Exists(Path.Combine(fake, "mods", "kh2", "Someone")) && !Cartridge.AllMods().Contains("Someone/mod"), "remove: gone from the list, no empty folder left");
            var back = Install.Kept().First(k => k.Name == "Someone/mod" && File.ReadAllText(Path.Combine(k.Folder, "s.bin")) == "v4"); Install.PutBack(back); Push("v5", "Hat 5"); Install.Update("Someone/mod", null);
            Ok(File.ReadAllText(At("Someone/mod", "s.bin")) == "v5", "remove: put back, and it still updates");
            Ok(Refused(() => Install.Fetch(new Install.Found { Name = "x/y", Kind = "GitHub", Url = Path.Combine(root, "nope") }, null))?.Contains("nothing was installed") == true, "install: a download that fails installs nothing");
            Ok(File.ReadAllText(Path.Combine(fake, "mods-KH2.txt")) == "Mine\n", "install: OpenKH's tick list was never touched");
        }
        catch (Exception e) { Ok(false, "install: " + e); }
        finally { Program.S.OpenKh = real; try { Clean(); } catch { } }
    }
}
