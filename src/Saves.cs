using System.Buffers.Binary;

namespace TwilightStudEo;

// A backup in the list: "Dec 27, 4:57 PM  daily" for the folder "2026-12-27_16-57-44 daily".
record Saved(string Folder)
{
    public override string ToString() => Folder.Length > 19 && DateTime.TryParseExact(Folder[..19], "yyyy-MM-dd_HH-mm-ss", null, System.Globalization.DateTimeStyles.None, out var t)
        ? t.ToString(t.Year == DateTime.Now.Year ? "MMM d, h:mm tt" : "MMM d yyyy, h:mm tt") + "   " + Folder[20..] : Folder;
}

// KH 1.5+2.5 (Steam) saves. Facts (2026-11-29): saves live in Documents\My Games\KINGDOM HEARTS HD 1.5+2.5 ReMIX\Steam\<id>\.
// Each is a PNG; the save is in an `sqEX` chunk whose first 16 bytes are the account tag. A save from another account
// loads once its tag is swapped for one of ours.
static class Saves
{
    public static readonly string[] Names = { "KHIIFM_WW.png", "KHFM_WW.png", "KHReCoM_WW.png", "KH1.5+2.5_system_WW.png", "KHFM_Theater_WW.png" };
    public static string Label(string n) => n switch
    {
        "KHIIFM_WW.png" => "KH2", "KHFM_WW.png" => "KH1", "KHReCoM_WW.png" => "Re:CoM",
        "KH1.5+2.5_system_WW.png" => "System", "KHFM_Theater_WW.png" => "Theater", _ => n
    };
    public static string Root { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "My Games", "KINGDOM HEARTS HD 1.5+2.5 ReMIX", "Steam");
    public static string BackupRoot => Path.Combine(Program.S.Home, "backups", "saves");

    // The one account folder with saves in it. More than one: stop rather than guess.
    public static string Folder()
    {
        if (!Directory.Exists(Root)) throw new Stop("No KH save folder: " + Root);
        var ds = Directory.GetDirectories(Root).Where(d => Names.Any(n => File.Exists(Path.Combine(d, n)))).ToList();
        if (ds.Count != 1) throw new Stop($"Found {ds.Count} account folders with saves under {Root}; expected one.");
        return ds[0];
    }

    public static string Blocker()
    {
        if (System.Diagnostics.Process.GetProcesses().Any(p => p.ProcessName.StartsWith("KINGDOM HEARTS"))) return "Close Kingdom Hearts first.";
        if (Program.S.BusyFile != "" && File.Exists(Program.S.BusyFile)) return Program.S.BusyNote != "" ? Program.S.BusyNote : "Another program has set your real save aside. Finish there first.";
        return null;
    }

    public static string BackupNow(string why)
    {
        var src = Folder();
        var stem = Path.Combine(BackupRoot, DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + " " + why);
        var d = stem; for (int n = 2; Directory.Exists(d); n++) d = stem + " (" + n + ")";
        Directory.CreateDirectory(d);
        int c = 0;
        foreach (var n in Names) { var f = Path.Combine(src, n); if (File.Exists(f)) { File.Copy(f, Path.Combine(d, n)); c++; } }
        foreach (var old in Directory.GetDirectories(BackupRoot).OrderByDescending(Directory.GetCreationTimeUtc).Skip(25))
            try { Directory.Delete(old, true); } catch { }
        return $"Backed up {c} save files to {Path.GetFileName(d)}.";
    }

    public static List<string> Backups() => !Directory.Exists(BackupRoot) ? new() :
        Directory.GetDirectories(BackupRoot).OrderByDescending(Directory.GetCreationTimeUtc).Select(Path.GetFileName).ToList();

    public static string Restore(string backup, string name)
    {
        var b = Blocker(); if (b != null) throw new Stop(b);
        var src = Path.Combine(BackupRoot, backup, name);
        if (!File.Exists(src)) throw new Stop(Label(name) + " isn't in that backup.");
        BackupNow("before restore");
        File.Copy(src, Path.Combine(Folder(), name), true);
        return $"{Label(name)} save restored from {backup}. (What was there before is backed up.)";
    }

    // ---- account tag ----
    static (int data, int len) FindSqex(byte[] png)
    {
        if (png.Length < 8 || png[1] != 'P' || png[2] != 'N' || png[3] != 'G') throw new Stop("That isn't a KH save (not a PNG).");
        int p = 8;
        while (p + 12 <= png.Length)
        {
            int len = (int)BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(p));
            if (png[p + 4] == 's' && png[p + 5] == 'q' && png[p + 6] == 'E' && png[p + 7] == 'X') return (p + 8, len);
            p += 12 + len;
        }
        throw new Stop("No save data (sqEX chunk) in that file.");
    }

    // PNG chunk checksum (CRC-32), written here so no package download is needed
    static readonly uint[] T = Enumerable.Range(0, 256).Select(n => { uint c = (uint)n; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; return c; }).ToArray();
    public static uint Crc(ReadOnlySpan<byte> b) { uint c = 0xFFFFFFFFu; foreach (var x in b) c = T[(c ^ x) & 0xFF] ^ (c >> 8); return c ^ 0xFFFFFFFFu; }

    public static byte[] Tag(byte[] png) { var (d, _) = FindSqex(png); return png.AsSpan(d, 16).ToArray(); }

    // Put `tag` into a copy of `png` and fix that chunk's PNG checksum.
    public static byte[] Retag(byte[] png, byte[] tag)
    {
        var o = (byte[])png.Clone(); var (d, len) = FindSqex(o);
        tag.CopyTo(o, d);
        var crc = Crc(o.AsSpan(d - 4, len + 4));
        BinaryPrimitives.WriteUInt32BigEndian(o.AsSpan(d + len), crc);
        return o;
    }

    public static bool CrcOk(byte[] png)
    {
        var (d, len) = FindSqex(png);
        return Crc(png.AsSpan(d - 4, len + 4)) == BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(d + len));
    }

    // A friend's save -> one that loads on this account. Writes a new file; never touches the save folder.
    public static string MakeMine(string friendFile, string outFile)
    {
        var name = Names.FirstOrDefault(n => n.Equals(Path.GetFileName(friendFile), StringComparison.OrdinalIgnoreCase));
        var mineFile = Names.Select(n => Path.Combine(Folder(), n)).FirstOrDefault(File.Exists) ?? throw new Stop("None of your own saves found to copy the tag from.");
        var mine = Tag(File.ReadAllBytes(mineFile));
        var fr = File.ReadAllBytes(friendFile);
        if (Tag(fr).SequenceEqual(mine)) { File.Copy(friendFile, outFile, true); return "That save is already from your account; copied as is."; }
        File.WriteAllBytes(outFile, Retag(fr, mine));
        return "Made a copy that loads on your account: " + outFile;
    }

    public static string PutInPlace(string fixedFile)
    {
        var b = Blocker(); if (b != null) throw new Stop(b);
        var name = Names.FirstOrDefault(n => n.Equals(Path.GetFileName(fixedFile), StringComparison.OrdinalIgnoreCase))
            ?? throw new Stop("Keep the game's file name (for example KHIIFM_WW.png) so it's clear which game it's for.");
        var mine = Tag(File.ReadAllBytes(Names.Select(n => Path.Combine(Folder(), n)).First(File.Exists)));
        if (!Tag(File.ReadAllBytes(fixedFile)).SequenceEqual(mine)) throw new Stop("That file still has another account's tag. Use \"Make a friend's save mine\" first.");
        BackupNow("before friend save");
        File.Copy(fixedFile, Path.Combine(Folder(), name), true);
        return $"{Label(name)} save replaced. Your old one is backed up.";
    }
}
