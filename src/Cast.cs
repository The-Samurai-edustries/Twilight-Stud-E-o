using System.Text;
using System.Text.RegularExpressions;

namespace TwilightStudEo;

// Who plays who: turns a mod named "Somebody as P2 (co-op, shaded)" into Player 2 = Somebody (shaded).
// Any mod named "<someone> as <Sora|P2|Donald|Goofy|Riku>" shows up by itself. So does "<title> (player 2)", the name the co-op mod's
// own-model helper gives (those need no settings: the co-op mod finds player 2's own files by itself).
// Player 2 (read from kh2coop.ini and the mods' own notes, 2026-12-24): the P2 mods replace the Timeless River outfit, so they need
// p2_look=4, and they add the book pages p2_book_page=74 asks for. Without such a mod, look 4 is black-and-white Sora and
// page 74 doesn't exist, so the pick always writes both. Look 0 uses Sora's own model: whatever Player 1 looks like.
static class Cast
{
    public record Option(string Label, string Mod, int Look = 0) { public override string ToString() => Label; }
    public static readonly (string Key, string Title)[] Roles = { ("Sora", "Player 1"), ("P2", "Player 2"), ("Donald", "Donald"), ("Goofy", "Goofy"), ("Riku", "Riku") };
    // "Somebody as P2, own models (shaded)", "Somebody as Riku 2 (shaded)": a number or a few words after the role are fine too.
    static readonly Regex Name = new(@"^(?:E-Dustries )?(?<who>.+) as (?<role>Sora|P2|Donald|Goofy|Riku)(?: (?<nr>\d+))?(?:, (?<part>[^()]+?))?(?: \((?<how>.*)\))?$");

    static bool OwnModel(string mod) => mod.EndsWith(" (player 2)", StringComparison.OrdinalIgnoreCase);
    public static string RoleOf(string mod) => OwnModel(mod) ? "P2" : Name.Match(mod) is { Success: true } m && GoesWith(mod) == null ? m.Groups["role"].Value : null;

    // An extra part of a pick ("Goes with Somebody as Riku 2." in its description, like his cutscenes): ticked and unticked along with it.
    static readonly Dictionary<string, string> extra = new();
    public static string GoesWith(string mod)
    {
        if (!Name.Match(mod).Groups["part"].Success) return null;
        var key = Program.S.OpenKh + "|" + mod; if (extra.TryGetValue(key, out var v)) return v;
        try { var m = Regex.Match(Cartridge.Read(mod).Description ?? "", @"Goes with ([^.]+)\."); v = m.Success ? m.Groups[1].Value.Trim() : null; } catch (Stop) { }
        return extra[key] = v;
    }
    // Should this mod be ticked when "pick" plays "role"? null = not this pick's business.
    public static bool? Wanted(string mod, string role, string pick) =>
        RoleOf(mod) == role ? mod == pick : GoesWith(mod) is { } w && Name.Match(mod).Groups["role"].Value == role ? pick != null && (pick == w || pick.StartsWith(w + " (")) : null;

    static string LabelOf(string mod)
    {
        if (OwnModel(mod)) return mod[..^" (player 2)".Length].Split('/')[^1];
        var m = Name.Match(mod); var how = string.Join(", ", m.Groups["how"].Value.Split(',').Select(x => x.Trim()).Where(x => x != "" && x != "co-op"));
        return m.Groups["who"].Value + (m.Groups["nr"].Success ? " " + m.Groups["nr"].Value : "") + (m.Groups["part"].Success ? ", " + m.Groups["part"].Value : "") + (how == "" ? "" : " (" + how + ")");
    }

    public static List<Option> Options(string role, IEnumerable<string> all)
    {
        var r = new List<Option>();
        if (role == "P2") r.Add(new("Same as Player 1", null, 0)); else r.Add(new("Normal " + role, null));
        r.AddRange(all.Where(m => RoleOf(m) == role).Select(m => new Option(LabelOf(m), m, role == "P2" ? 4 : 0)).OrderBy(o => o.Label, StringComparer.OrdinalIgnoreCase));
        if (role == "P2") r.AddRange(new Option[] { new("Sora, black and white", null, 4), new("Sora, Halloween (not tried yet)", null, 1), new("Sora, Christmas (not tried yet)", null, 2), new("Sora, Space Paranoids (not tried yet)", null, 3) });
        return r;
    }

    // "Do not tick together with X." in a mod's own description.
    public static List<(string Mod, string With)> Conflicts(IList<string> on)
    {
        var r = new List<(string, string)>();
        foreach (var m in on)
            foreach (Match x in Regex.Matches(Cartridge.Read(m).Description ?? "", @"Do not tick together with ([^.]+)\."))
                foreach (var o in on) if (o != m && o.Contains(x.Groups[1].Value.Trim(), StringComparison.OrdinalIgnoreCase)) r.Add((m, o));
        return r;
    }

    static string Ini => Path.Combine(Vanilla.GamePath(), "kh2coop.ini");
    static string Get(string key)
    {
        try { return Regex.Match(File.ReadAllText(Ini, Encoding.Latin1), "(?m)^" + key + @"=([^\r\n;]*)").Groups[1].Value.Trim(); } catch { return ""; }
    }
    public static int IniLook() => int.TryParse(Get("p2_look"), out var n) ? n : 0;

    // Player 2's settings to go with these ticks. look = the pick when no P2 mod is ticked. Says what changed, "" if nothing.
    public static string SetPlayer2(IList<string> on, int look)
    {
        if (!File.Exists(Ini)) return "";
        bool mod = on.Any(m => RoleOf(m) == "P2" && !OwnModel(m)); if (on.Any(OwnModel)) look = 0;
        var want = new[] { ("p2_look", mod ? "4" : look.ToString()), ("p2_book_page", mod ? "74" : "0") };
        var t = File.ReadAllText(Ini, Encoding.Latin1); var was = t; var said = new List<string>();   // Latin1: every other byte stays as it is
        foreach (var (key, v) in want)
        {
            var rx = new Regex("(?m)^" + key + @"=[^\r\n;]*");
            var m = rx.Match(t); if (!m.Success) continue;   // an older co-op build without this setting
            if (m.Value.Trim() == key + "=" + v) continue;
            said.Add(m.Value.Trim() + " -> " + v); t = rx.Replace(t, key + "=" + v, 1);
        }
        if (t == was) return "";
        File.WriteAllText(Ini, t, Encoding.Latin1);
        return string.Join(", ", said);
    }
}
