namespace TwilightStudEo;

// --selftest: everything on made-up mods, saves and folders in the temp folder. Your own OpenKH, game and saves are never touched; the update check asks GitHub once.
static class SelfTest
{
    public static int Run()
    {
        var log = new List<string>(); int bad = 0;
        void Ok(bool c, string m) { log.Add((c ? "PASS " : "FAIL ") + m); if (!c) bad++; }
        // packages and friend zips, on a fake OpenKH folder with made-up mods
        var real = Program.S.OpenKh; var never = Program.S.NeverShare; var names = Program.S.MyNames;
        var fake = Path.Combine(Path.GetTempPath(), "twilight-selftest-openkh");
        void Made(string name, string author, string desc, params (string File, string Method)[] files)
        {
            var d = Path.Combine(fake, "mods", "kh2", name); Directory.CreateDirectory(d); File.WriteAllText(Path.Combine(d, "s.bin"), "from " + name);
            File.WriteAllText(Path.Combine(d, "mod.yml"), $"title: {name}\noriginalAuthor: \"{author}\"\ndescription: \"{desc}\"\ngame: kh2\nassets:\n" + string.Concat(files.Select(f => $"- name: {f.File}\n  method: {f.Method}\n  source:\n  - name: s.bin\n")));
        }
        try
        {
            if (Directory.Exists(fake)) Directory.Delete(fake, true);
            Made("My voice", "Swap-E", "", ("voice/a.bin", "copy"), ("obj/both.bin", "copy")); Made("My floor", "Me", "", ("map/b.bin", "copy"));
            Made("Theirs", "Somebody", "", ("obj/both.bin", "copy")); Made("Secret", "Me (private)", "", ("obj/c.bin", "copy")); Made("Needs Zebra", "Me", "Needs the Zebra mod.", ("obj/d.bin", "copy"));
            Program.S.OpenKh = fake; Program.S.NeverShare = new() { "zebra" }; Program.S.MyNames = new() { "Me" };
            Ok(Package.ModFolders().Count == 5, "package: finds the mods");
            var two = new[] { "My voice", "My floor" }; var p = Package.Open("selftest-two", two);
            Ok(p.Scan().Count == 0, "package: two mods that don't touch the same file don't clash");
            var b = p.Build(false); var y = File.ReadAllText(Path.Combine(b, "mod.yml")); var once = y.Split('\n').Where(l => l.StartsWith("- name: ")).Select(l => l.Trim()).ToList();
            Ok(once.Count == 3 && once.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3, "package: every game file listed once");
            var fight = Package.Open("selftest-fight", new[] { "My voice", "Theirs" }); var cs = fight.Scan();
            Ok(cs.Count == 1 && cs[0].NeedsPick && cs[0].Today == "My voice", "package: sees the clash and who wins today");
            try { fight.Build(false); Ok(false, "package: a clash without a pick must stop"); } catch (Stop) { Ok(true, "package: a clash without a pick stops"); }
            fight.SavePicks(new() { ["obj/both.bin"] = "Theirs" }); var fb = fight.Build(false); var fy = File.ReadAllText(Path.Combine(fb, "mod.yml"));
            Ok(System.Text.RegularExpressions.Regex.Matches(fy, "both.bin").Count == 1 && Directory.GetFiles(fb, "s.bin", SearchOption.AllDirectories).Any(f => File.ReadAllText(f) == "from Theirs"), "package: your pick wins");
            var there = Package.PutInOpenKh(b, "selftest two"); Ok(File.Exists(Path.Combine(there, "mod.yml")) && Package.IsOurPackage(Path.GetFileName(there)), "package: goes into OpenKH as its own mod");
            Ok(FriendZip.Blocked("Secret") && FriendZip.Blocked("Needs Zebra") && !FriendZip.Blocked("My voice") && !FriendZip.Blocked("Theirs"), "friend zip: private and never-share mods are blocked, and only those");
            Ok(FriendZip.OursMod("My voice") && FriendZip.OursMod("My floor") && !FriendZip.OursMod("Theirs"), "friend zip: asks about somebody else's mod, not about yours");
            var zip = FriendZip.Make(b, "selftest-two", two); int files = Directory.GetFiles(b, "*", SearchOption.AllDirectories).Length;
            using (var z = System.IO.Compression.ZipFile.OpenRead(zip)) Ok(z.Entries.Count == files + 1 && z.GetEntry("mod.yml") != null && z.GetEntry("HOW TO INSTALL.txt") != null, $"friend zip: {files} files + install steps, mod.yml at the top");
            File.Delete(zip);
            try { FriendZip.Make(b, "x", new[] { "Secret" }); Ok(false, "friend zip: a private mod must be refused"); } catch (Stop) { Ok(true, "friend zip: a private mod is refused"); }
            foreach (var n in new[] { "selftest-two", "selftest-fight" }) { File.Delete(Path.Combine(Package.WorkDir, n + ".json")); File.Delete(Path.Combine(Package.WorkDir, n + ".picks.json")); Directory.Delete(Path.Combine(Package.WorkDir, "build", n), true); }
        }
        catch (Exception e) { Ok(false, "package: " + e.Message); }
        finally { Program.S.OpenKh = real; Program.S.NeverShare = never; Program.S.MyNames = names; try { Directory.Delete(fake, true); } catch { } }
        // vanilla switch, on a fake OpenKH folder (never the real one)
        try
        {
            if (Directory.Exists(fake)) Directory.Delete(fake, true);
            Directory.CreateDirectory(Path.Combine(fake, "mod", "kh2", "obj"));
            File.WriteAllText(Path.Combine(fake, "mod", "kh2", "obj", "a.mdlx"), "x");
            File.WriteAllText(Path.Combine(fake, "mods-KH2.txt"), "Some mod\r\n");
            var game = Path.Combine(fake, "game"); Directory.CreateDirectory(game);
            File.WriteAllText(Path.Combine(fake, "mods-manager.yml"), "pcReleaseLocation: " + game + Environment.NewLine);
            Program.S.OpenKh = fake;
            if (Vanilla.GamePath() != game) throw new Exception("the fake game folder isn't the one in use");   // never touch the real one
            Ok(!Vanilla.IsVanilla && Vanilla.ActiveFiles == 1, "fake: modded at start");
            Vanilla.GoVanilla();
            Ok(Vanilla.IsVanilla && Vanilla.ParkedFiles == 1, "fake: vanilla parks the file");
            Ok(File.ReadAllText(Path.Combine(fake, "mods-KH2.txt")) == "Some mod\r\n", "fake: tick list untouched");
            Vanilla.BackToModded();
            Ok(!Vanilla.IsVanilla && Vanilla.ParkedFiles == 0 && Vanilla.ActiveFiles == 1, "fake: back to modded");
            Vanilla.GoVanilla(); Directory.CreateDirectory(Path.Combine(fake, "mod", "kh2")); File.WriteAllText(Path.Combine(fake, "mod", "kh2", "new.bin"), "y");
            try { Vanilla.BackToModded(); Ok(false, "fake: newer build must not be overwritten"); } catch (Stop) { Ok(File.Exists(Path.Combine(fake, "mod", "kh2", "new.bin")) && Vanilla.ParkedFiles == 1, "fake: newer build kept, parked kept"); }
            // the co-op mod's loader in the (fake) game folder
            string dll = Path.Combine(game, "dinput8.dll"), core = Path.Combine(game, "kh2coop_core.dll"), dllParked = dll + ".parked-by-twilight-stud-e-o";
            Directory.Delete(Vanilla.Parked, true);
            File.WriteAllText(dll, "someone else's");
            Vanilla.GoVanilla();
            Ok(Vanilla.IsVanilla && File.Exists(dll), "fake: another mod's dinput8.dll is left alone");
            Vanilla.BackToModded();
            File.WriteAllText(dll, "co-op"); File.WriteAllText(core, "core");
            Ok(Vanilla.CoopOn, "fake: co-op mod seen");
            Vanilla.GoVanilla();
            Ok(Vanilla.IsVanilla && !File.Exists(dll) && File.Exists(core) && Vanilla.ParkedFiles == 1 && Vanilla.CanGoBack, "fake: vanilla parks the co-op loader and the mods");
            Vanilla.BackToModded();
            Ok(File.ReadAllText(dll) == "co-op" && !File.Exists(dllParked) && Vanilla.ActiveFiles == 1, "fake: co-op loader and mods both back");
            Directory.Delete(Vanilla.ModKh2, true);
            Ok(!Vanilla.IsVanilla, "fake: co-op alone still counts as modded");
            Vanilla.GoVanilla(); Ok(Vanilla.IsVanilla && Vanilla.CanGoBack, "fake: co-op alone can be parked");
            Vanilla.BackToModded(); Ok(Vanilla.CoopOn, "fake: co-op alone comes back");
            Directory.CreateDirectory(Vanilla.ModKh2); File.WriteAllText(Path.Combine(Vanilla.ModKh2, "a.bin"), "a");
            Vanilla.GoVanilla(); Directory.CreateDirectory(Vanilla.ModKh2); File.WriteAllText(Path.Combine(Vanilla.ModKh2, "b.bin"), "b");
            try { Vanilla.BackToModded(); Ok(false, "fake: must say the parked mods are older"); }
            catch (Stop) { Ok(Vanilla.CoopOn && Vanilla.ParkedFiles == 1 && File.Exists(Path.Combine(Vanilla.ModKh2, "b.bin")), "fake: new OpenKH build kept, co-op still comes back"); }
            Directory.Delete(Vanilla.Parked, true); Vanilla.GoVanilla(); File.WriteAllText(dll, "newer co-op");
            try { Vanilla.BackToModded(); Ok(false, "fake: must say the parked co-op is older"); }
            catch (Stop) { Ok(File.ReadAllText(dll) == "newer co-op" && File.ReadAllText(dllParked) == "co-op" && Vanilla.ActiveFiles == 1, "fake: newer co-op build kept, mods come back"); }
        }
        catch (Exception e) { Ok(false, "vanilla: " + e.Message); }
        finally { Program.S.OpenKh = real; try { Directory.Delete(fake, true); } catch { } }
        // the cartridge: OpenKH's patcher run from here, on a fake OpenKH folder with two tiny mods that fight over one file
        try
        {
            if (Directory.Exists(fake)) Directory.Delete(fake, true);
            void Mod(string n, string extra)
            {
                var d = Path.Combine(fake, "mods", "kh2", n); Directory.CreateDirectory(d);
                File.WriteAllText(Path.Combine(d, "s.bin"), "from " + n);
                File.WriteAllText(Path.Combine(d, "mod.yml"), "title: " + n + "\nassets:\n- name: obj/shared.bin\n  method: copy\n  source:\n  - name: s.bin\n- name: obj/" + extra + "\n  method: copy\n  source:\n  - name: s.bin\n");
            }
            Mod("A", "a.bin"); Mod("Auth/B", "b.bin"); Mod("C", "c.bin");
            var game = Path.Combine(fake, "game"); Directory.CreateDirectory(game);
            File.WriteAllText(Path.Combine(fake, "mods-manager.yml"), "gameEdition: 2\nextractedGameDataPath: " + fake + "\npcReleaseLanguage: en\npcVersion: Steam\npcReleaseLocation: " + game + "\n");
            File.WriteAllText(Path.Combine(fake, "mods-KH2.txt"), "Auth/B\nA\nGone\n");
            Program.S.OpenKh = fake;
            if (Vanilla.GamePath() != game) throw new Exception("the fake game folder isn't the one in use");
            string Got(string f) { var p = Path.Combine(Vanilla.ModKh2, "obj", f); return File.Exists(p) ? File.ReadAllText(p) : null; }
            Ok(Cartridge.AllMods().SequenceEqual(new[] { "A", "Auth/B", "C" }), "fake: finds plain and GitHub-style mods");
            Ok(Cartridge.Ticked().SequenceEqual(new[] { "Auth/B", "A" }), "fake: reads OpenKH's ticks in order, skips a deleted mod");
            Ok(Cartridge.Shared(Cartridge.Ticked()) is [("Auth/B", "A", 1)], "fake: sees the shared file and who wins");
            Cartridge.Build(Cartridge.Ticked());
            Ok(Got("shared.bin") == "from Auth/B" && Got("a.bin") == "from A" && Got("b.bin") == "from Auth/B" && Got("c.bin") == null, "fake: build, the higher mod wins, unticked stays out");
            Ok(File.ReadAllLines(Path.Combine(Vanilla.ModKh2, "patch-package-map.txt")).Length == 3, "fake: package map written");
            Cartridge.Build(new[] { "A", "Auth/B" });
            Ok(Got("shared.bin") == "from A" && Cartridge.Ticked().SequenceEqual(new[] { "A", "Auth/B" }), "fake: other order, other winner, ticks saved for OpenKH");
            File.Delete(Path.Combine(fake, "mods", "kh2", "C", "s.bin"));
            try { Cartridge.Build(new[] { "C" }); Ok(false, "fake: a mod with a missing file must stop"); }
            catch (Stop) { Ok(Got("shared.bin") == "from A" && Cartridge.Ticked().Count == 2 && Directory.GetDirectories(Path.Combine(fake, "mod")).Length == 1, "fake: a broken mod changes nothing"); }
            var needs = Path.Combine(fake, "mods", "kh2", "D"); Directory.CreateDirectory(needs);
            File.WriteAllText(Path.Combine(needs, "mod.yml"), "title: D\nassets:\n- name: 00objentry.bin\n  method: listpatch\n  type: List\n  source:\n  - name: o.yml\n    type: objentry\n");
            try { Cartridge.Build(new[] { "D", "A" }); Ok(false, "fake: missing game files must ask first"); }
            catch (NeedsGameFiles) { Ok(Got("b.bin") == "from Auth/B", "fake: missing game files ask first, nothing changed"); }
            Cartridge.Build(new[] { "D", "A" }, true); Ok(Got("a.bin") == "from A" && Got("b.bin") == null, "fake: and build like OpenKH when told to");
            Vanilla.GoVanilla(); Cartridge.Build(new[] { "A" });
            Ok(Got("a.bin") == "from A" && Vanilla.ParkedFiles == 0, "fake: building after vanilla turns mods on and clears the parked build");
            Vanilla.GoVanilla(); Ok(Vanilla.IsVanilla, "fake: and vanilla still works after that"); Vanilla.BackToModded();
            Cartridge.Build(Array.Empty<string>()); Ok(Got("a.bin") == null, "fake: nothing ticked = no mods");
            File.WriteAllText(Path.Combine(game, "dinput8.dll"), "co-op"); File.WriteAllText(Path.Combine(game, "kh2coop_core.dll"), "core");
            Vanilla.SetCoop(false); Ok(!Vanilla.CoopOn && Vanilla.CoopParked, "fake: co-op off by itself");
            Vanilla.SetCoop(true); Ok(Vanilla.CoopOn && !Vanilla.CoopParked, "fake: co-op back on by itself");
        }
        catch (Exception e) { Ok(false, "cartridge: " + e.Message); }
        finally { Program.S.OpenKh = real; try { Directory.Delete(fake, true); } catch { } }
        // the cast: names from made-up mods, Player 2's settings on a fake game folder
        try
        {
            string cut = "Me as Riku, cutscenes", two2 = "Me as Riku 2 (shaded)";
            Made("Me as Sora", "Me", "Do not tick together with Me as P2.", ("obj/P_EX100.mdlx", "copy")); Made("Me as P2 (co-op, shaded)", "Me", "", ("obj/P_EX100_WI.mdlx", "copy")); Made("Friend as Donald", "Me", "", ("obj/N1.bin", "copy"));
            Made("Me as Riku", "Me", "", ("obj/R.bin", "copy")); Made(two2, "Me", "", ("obj/R.bin", "copy")); Made(cut, "Me", "Goes with Me as Riku 2.", ("obj/R2.bin", "copy")); Made("Robot Sora (player 2)", "Me", "", ("obj/P2_EX100.mdlx", "copy"));
            Program.S.OpenKh = fake; var have = Cartridge.AllMods();
            Ok(Cast.RoleOf("Me as P2 (co-op, shaded)") == "P2" && Cast.RoleOf("Me as Terra") == null && Cast.RoleOf("My floor") == null && Cast.RoleOf("Me as P2, own models (shaded)") == "P2" && Cast.RoleOf(two2) == "Riku" && Cast.RoleOf("Robot Sora (player 2)") == "P2", "cast: roles read from names");
            Ok(Cast.Options("P2", have).Any(o => o.Label == "Robot Sora") && Cast.Options("P2", have).Any(o => o.Label == "Me (shaded)") && Cast.Options("Donald", have).Count == 2 && Cast.Options("Goofy", have).Count == 1, "cast: everybody shows up in their own list");
            Ok(Cast.Conflicts(new[] { "Me as Sora", "Me as P2 (co-op, shaded)" }).Count == 1 && Cast.Conflicts(new[] { "Me as Sora", "Friend as Donald" }).Count == 0, "cast: \"do not tick together\" is seen");
            Ok(Cast.RoleOf(cut) == null && Cast.Wanted(cut, "Riku", two2) == true && Cast.Wanted(cut, "Riku", "Me as Riku") == false && Cast.Wanted(cut, "Sora", null) == null && Cast.Wanted(two2, "Riku", null) == false, "cast: an extra part follows its own pick, and only that one");
            Directory.CreateDirectory(Path.Combine(fake, "game"));
            File.WriteAllText(Path.Combine(fake, "mods-manager.yml"), "pcReleaseLocation: " + Path.Combine(fake, "game") + "\n");
            var ini = Path.Combine(fake, "game", "kh2coop.ini"); var text = "; p2_look=9 in a comment\r\np2_look=4\r\n; caf\u00e9\r\np2_book_page=74\r\ncache_mb=64\r\n";
            File.WriteAllText(ini, text, System.Text.Encoding.Latin1);
            Program.S.OpenKh = fake; if (Vanilla.GamePath() != Path.Combine(fake, "game")) throw new Exception("the fake game folder isn't the one in use");
            var p2mod = new[] { "Me as P2 (co-op)" };
            Ok(Cast.SetPlayer2(p2mod, 0) == "" && File.ReadAllText(ini, System.Text.Encoding.Latin1) == text, "fake: a P2 mod already set = settings untouched");
            Ok(Cast.SetPlayer2(new[] { "Me as P2, own models (shaded)" }, 0) == "" && File.ReadAllText(ini, System.Text.Encoding.Latin1) == text, "fake: one with a few more words too");
            Cast.SetPlayer2(Array.Empty<string>(), 0);
            Ok(File.ReadAllText(ini, System.Text.Encoding.Latin1) == text.Replace("\np2_look=4", "\np2_look=0").Replace("p2_book_page=74", "p2_book_page=0"), "fake: Player 2 same as Player 1 = look 0 and book page 0, nothing else changed");
            Cast.SetPlayer2(p2mod, 0); Ok(File.ReadAllText(ini, System.Text.Encoding.Latin1) == text, "fake: and back again, byte for byte");
            Cast.SetPlayer2(new[] { "Robot Sora (player 2)" }, 4); Ok(File.ReadAllText(ini, System.Text.Encoding.Latin1).Contains("\np2_look=0"), "fake: a (player 2) mod needs no outfit setting");
        }
        catch (Exception e) { Ok(false, "cast: " + e.Message); }
        finally { Program.S.OpenKh = real; try { Directory.Delete(fake, true); } catch { } }
        InstallTest.Run(Ok);
        // saves: a made-up save in a made-up account folder
        var root = Saves.Root;
        try
        {
            byte[] Save(byte tag)
            {
                var data = Enumerable.Repeat(tag, 16).Concat(Enumerable.Range(0, 400).Select(i => (byte)(i * 7))).ToArray(); var o = new List<byte> { 137, 80, 78, 71, 13, 10, 26, 10 };
                foreach (var (n, d) in new[] { ("IHDR", new byte[13]), ("sqEX", data), ("IEND", Array.Empty<byte>()) })
                {
                    var body = System.Text.Encoding.ASCII.GetBytes(n).Concat(d).ToArray(); var len = BitConverter.GetBytes(d.Length); Array.Reverse(len); var crc = BitConverter.GetBytes(Saves.Crc(body)); Array.Reverse(crc);
                    o.AddRange(len); o.AddRange(body); o.AddRange(crc);
                }
                return o.ToArray();
            }
            var tmp = Path.Combine(Path.GetTempPath(), "twilight-selftest-saves"); if (Directory.Exists(tmp)) Directory.Delete(tmp, true);
            Saves.Root = Path.Combine(tmp, "Steam"); Directory.CreateDirectory(Path.Combine(Saves.Root, "123")); Directory.CreateDirectory(Path.Combine(tmp, "friend"));
            var mine = Save(1); var friends = Save(2); var ff = Path.Combine(tmp, "friend", "KHIIFM_WW.png"); File.WriteAllBytes(Path.Combine(Saves.Root, "123", "KHIIFM_WW.png"), mine); File.WriteAllBytes(ff, friends);
            Ok(Saves.CrcOk(mine) && Saves.Retag(mine, Saves.Tag(mine)).SequenceEqual(mine), "saves: same tag in = same bytes out");
            var fixedFile = Path.Combine(tmp, "fixed.png"); Saves.MakeMine(ff, fixedFile); var got = File.ReadAllBytes(fixedFile);
            Ok(got.SequenceEqual(mine) && Saves.CrcOk(got) && File.ReadAllBytes(ff).SequenceEqual(friends), "saves: a friend's save gets your tag and a right checksum, theirs stays as it was");
            File.WriteAllBytes(ff, new byte[] { 1, 2, 3 }); try { Saves.MakeMine(ff, fixedFile); Ok(false, "saves: a wrong file must be refused"); } catch (Stop) { Ok(true, "saves: a file that isn't a save is refused"); }
            Directory.Delete(tmp, true);
        }
        catch (Exception e) { Ok(false, "saves: " + e.Message); }
        finally { Saves.Root = root; }
        try
        {
            var u = Updates.CheckAll().GetAwaiter().GetResult();
            foreach (var i in u) log.Add($"  update: {i.Name} | yours {i.Yours} | newest {i.Latest} | {(i.Newer ? "NEWER" : "ok")}" + (i.Latest == "couldn't check" ? " | why: " + i.Note : ""));
            Ok(u.Any(i => i.Name == "OpenKH" && i.Latest != "couldn't check"), "update check reached GitHub for OpenKH");
        }
        catch (Exception e) { Ok(false, "updates: " + e.Message); }
#if LOCAL
        LocalTest.Run(Ok, log);
#endif
        File.WriteAllLines(Path.Combine(Program.S.Home, "selftest.log"), log);
        return bad;
    }
}
