using System.Net.Http;
using System.Text.Json;

namespace TwilightStudEo;

// Update checker: asks GitHub (read only, no sign-in, nothing about you sent) and TELLS. It never downloads or installs;
// "Open page" just opens the release page in the browser so you decide.
static class Updates
{
    public record Item(string Name, string Yours, string Latest, bool Newer, string Page, string Note);

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };
    static Updates() { Http.DefaultRequestHeaders.UserAgent.ParseAdd("TwilightStudEo-update-check"); Http.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json"); }
    static string Last => Path.Combine(Program.S.Home, "backups", "last-update-check.json");

    // one more try: the first call of a run failed twice out of about seven on 2026-12-24, while curl always got through
    public static async Task<JsonElement> Get(string url) => JsonDocument.Parse(await Text("https://api.github.com/" + url)).RootElement;
    public static async Task<string> Text(string url)
    {
        try { return await Http.GetStringAsync(url); }
        catch (Exception e) when (e is TaskCanceledException || e is HttpRequestException { StatusCode: null or >= System.Net.HttpStatusCode.InternalServerError }) { await Task.Delay(1000); return await Http.GetStringAsync(url); }
    }

    static int Num(string tag) => int.TryParse(new string(tag.Reverse().TakeWhile(char.IsDigit).Reverse().ToArray()), out var n) ? n : -1;

    public static async Task<List<Item>> CheckAll()
    {
        var r = new List<Item>();
        // 1. OpenKH itself
        try
        {
            var mine = File.ReadAllText(Path.Combine(Program.S.OpenKh, "openkh-release")).Trim();
            var j = await Get("repos/OpenKH/OpenKh/releases/latest");
            var tag = j.GetProperty("tag_name").GetString();
            var when = j.GetProperty("published_at").GetDateTime();
            r.Add(new("OpenKH", mine, $"{tag} ({when:yyyy-MM-dd})", Num(tag) > Num(mine), j.GetProperty("html_url").GetString(),
                "New OpenKH builds can change how mods load. Back up first; your mods folder stays as it is."));
        }
        catch (Exception e) { r.Add(new("OpenKH", "?", "couldn't check", false, "", e.Message)); }

        // the studio itself
        try
        {
            var mine = typeof(Updates).Assembly.GetName().Version.ToString(3); var j = await Get("repos/The-Samurai-edustries/Twilight-Stud-E-o/releases/latest"); var tag = j.GetProperty("tag_name").GetString();
            r.Add(new("Twilight Stud-E-o", mine, tag, Version.TryParse(tag.TrimStart('v'), out var v) && v > Version.Parse(mine), j.GetProperty("html_url").GetString(), "Unzip the new one over the old folder: your settings and backups stay."));
        }
        catch (Exception e) { r.Add(new("Twilight Stud-E-o", "?", "couldn't check", false, "https://github.com/The-Samurai-edustries/Twilight-Stud-E-o", e.Message)); }

        // 2. mods installed from GitHub (git copies): compare the commit you have with the newest one
        foreach (var d in GitMods())
        {
            var (repo, branch, sha) = d.Value;
            try
            {
                var j = await Get($"repos/{repo}/commits/{branch}");
                var latest = j.GetProperty("sha").GetString();
                var when = j.GetProperty("commit").GetProperty("committer").GetProperty("date").GetDateTime();
                r.Add(new(d.Key, sha[..7], $"{latest[..7]} ({when:yyyy-MM-dd})", !latest.StartsWith(sha, StringComparison.OrdinalIgnoreCase), $"https://github.com/{repo}/commits/{branch}",
                    "The Mods page can update it for you (when you choose to)."));
            }
            catch (Exception e) { r.Add(new(d.Key, sha[..7], "couldn't check", false, $"https://github.com/{repo}", e.Message)); }
        }

        // 3. KH-ReFined: no releases and no git copy, so compare dates
        var rf = Path.Combine(Program.S.ModsDir, "KH-ReFined");
        if (Directory.Exists(rf))
        {
            try
            {
                var j = await Get("repos/KH-ReFined/KH-ReFined/commits?per_page=1");
                var when = j[0].GetProperty("commit").GetProperty("committer").GetProperty("date").GetDateTime();
                var yours = Directory.GetFiles(rf, "mod.yml", SearchOption.AllDirectories).Select(File.GetLastWriteTime).DefaultIfEmpty(Directory.GetLastWriteTime(rf)).Max();
                r.Add(new("KH-ReFined", $"installed {yours:yyyy-MM-dd}", $"last change {when:yyyy-MM-dd}", when > yours.AddDays(1), "https://github.com/KH-ReFined/KH-ReFined",
                    "Dates only: a newer change on GitHub may or may not be a new version."));
            }
            catch (Exception e) { r.Add(new("KH-ReFined", "?", "couldn't check", false, "", e.Message)); }
        }
        try { File.WriteAllText(Last, JsonSerializer.Serialize(new { when = DateTime.Now, newer = r.Where(x => x.Newer).Select(x => x.Name) })); } catch { }
        return r;
    }

    // name -> (owner/repo, branch, commit) for every mods/kh2 folder (or one level down) that is a git copy of a GitHub repo
    public static Dictionary<string, (string, string, string)> GitMods()
    {
        var r = new Dictionary<string, (string, string, string)>();
        if (!Directory.Exists(Program.S.ModsDir)) return r;
        foreach (var d in Directory.GetDirectories(Program.S.ModsDir).SelectMany(x => new[] { x }.Concat(Directory.GetDirectories(x))))
        {
            var g = Path.Combine(d, ".git");
            if (!Directory.Exists(g)) continue;
            try
            {
                var url = File.ReadAllLines(Path.Combine(g, "config")).Select(l => l.Trim()).FirstOrDefault(l => l.StartsWith("url = "))?.Substring(6) ?? "";
                var m = System.Text.RegularExpressions.Regex.Match(url, @"github\.com[/:]([^/]+/[^/.]+)");
                if (!m.Success) continue;
                var head = File.ReadAllText(Path.Combine(g, "HEAD")).Trim();
                if (!head.StartsWith("ref: ")) { r[Path.GetRelativePath(Program.S.ModsDir, d)] = (m.Groups[1].Value, "HEAD", head); continue; }
                var refName = head[5..]; var branch = refName.Split('/').Last();
                var loose = Path.Combine(g, refName.Replace('/', Path.DirectorySeparatorChar));
                var sha = File.Exists(loose) ? File.ReadAllText(loose).Trim()
                    : File.ReadAllLines(Path.Combine(g, "packed-refs")).FirstOrDefault(l => l.EndsWith(" " + refName))?.Split(' ')[0];
                if (sha != null) r[Path.GetRelativePath(Program.S.ModsDir, d)] = (m.Groups[1].Value, branch, sha);
            }
            catch { }
        }
        return r;
    }

    public static bool DueToday()
    {
        try { return JsonDocument.Parse(File.ReadAllText(Last)).RootElement.GetProperty("when").GetDateTime().Date < DateTime.Today; } catch { return true; }
    }
}
