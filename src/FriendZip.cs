using System.IO.Compression;
using System.Text.RegularExpressions;

namespace TwilightStudEo;

// One zip a friend drops into OpenKH. Rules: a mod whose author line says "private", or that mentions a word from your never-share list
// (its own name, or a mod it needs), never goes in; someone else's mod goes in only after you confirm its maker said OK. Nothing is posted anywhere.
static class FriendZip
{
    public static string OutDir => Path.Combine(Program.S.Home, "friend zips");
    static IEnumerable<string> Yours => new[] { "Swap-E", "Station Mast-E-r" }.Concat(Program.S.MyNames);      // the two programs make mods out of your own voice and drawings
    static bool Named(string text) => Program.S.NeverShare.Any(w => w.Trim() != "" && text.Contains(w.Trim(), StringComparison.OrdinalIgnoreCase));

    public static string Author(string mod)
    {
        var y = Path.Combine(Program.S.ModsDir, mod, "mod.yml");
        if (!File.Exists(y)) return "";
        var m = Regex.Match(File.ReadAllText(y), @"^originalAuthor:\s*""?([^""\r\n]*)", RegexOptions.Multiline);
        return m.Success ? m.Groups[1].Value.Trim() : "";
    }

    public static bool Blocked(string mod)
    {
        var y = Path.Combine(Program.S.ModsDir, mod, "mod.yml");
        var text = File.Exists(y) ? File.ReadAllText(y) : "";
        return Named(mod) || Named(text) || Author(mod).Contains("private", StringComparison.OrdinalIgnoreCase);
    }

    public static bool OursMod(string mod) => Yours.Any(o => Author(mod).Equals(o, StringComparison.OrdinalIgnoreCase));

    public static string Make(string built, string name, IList<string> mods)
    {
        var bad = mods.Where(Blocked).ToList();
        if (bad.Count > 0) throw new Stop("Can't go in a friend zip (marked private, or on your never-share list): " + string.Join(", ", bad) + ". Untick it and try again.");
        if (Directory.GetFiles(built, "*", SearchOption.AllDirectories).Any(f => Named(Path.GetRelativePath(built, f))))       // nor any file named after one
            throw new Stop("The built package has a file named after something on your never-share list. Stopped; nothing was zipped.");
        Directory.CreateDirectory(OutDir);
        var folder = "Twilight Stud-E-o " + Package.Safe(name);
        var zip = Path.Combine(OutDir, folder + ".zip");
        if (File.Exists(zip)) File.Delete(zip);
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var f in Directory.GetFiles(built, "*", SearchOption.AllDirectories))
                z.CreateEntryFromFile(f, Path.GetRelativePath(built, f).Replace('\\', '/'), CompressionLevel.Optimal);
            var how = z.CreateEntry("HOW TO INSTALL.txt");
            using var w = new StreamWriter(how.Open());
            w.Write($"{folder}\r\nMade by Twilight Stud-E-o (E-Dustries) on {DateTime.Now:yyyy-MM-dd}. Private: please don't share it on.\r\n\r\n"
                + "Inside: " + string.Join(", ", mods) + "\r\n\r\n"
                + "You need: KINGDOM HEARTS HD 1.5+2.5 on PC with OpenKH's Mods Manager already set up (game extracted, Panacea on).\r\n\r\n"
                + "1. Close KH2.\r\n"
                + $"2. In OpenKH's folder, open mods\\kh2 and make a new folder called \"{folder}\".\r\n"
                + "3. Unzip everything from this zip into that folder (mod.yml must sit right inside it).\r\n"
                + "4. Open OpenKH's Mods Manager. Tick only this mod. Untick any mods it already contains.\r\n"
                + "5. Build and Run.\r\n\r\nTo turn it off: untick it in OpenKH and Build again.\r\n");
        }
        return zip;
    }
}
