using System.Diagnostics;
using System.Text.RegularExpressions;

namespace TwilightStudEo;

// First start: where is OpenKH? The studio looks by itself and only asks when it can't find it.
// Best clue: Panacea (OpenKH's loader in the game folder) keeps the path of OpenKH's `mod` folder in panacea_settings.txt.
static class Setup
{
    // Since release2-1816 the programs are in OpenKH's Apps folder; before that they were in OpenKH's own folder.
    public static string AppsOf(string openkh) => File.Exists(Path.Combine(openkh, "Apps", "OpenKh.Patcher.dll")) ? Path.Combine(openkh, "Apps") : openkh;
    public static bool Good(string openkh) => !string.IsNullOrWhiteSpace(openkh) && File.Exists(Path.Combine(AppsOf(openkh), "OpenKh.Patcher.dll"));

    public static string Starter(string openkh) =>
        new[] { "OpenKh.Tools.ModsManager.exe", "OpenKh.Launcher.exe", Path.Combine("Apps", "OpenKh.Tools.ModsManager.exe") }.FirstOrDefault(x => File.Exists(Path.Combine(openkh, x))) ?? "OpenKh.Launcher.exe";

    static IEnumerable<string> Libraries()
    {
        var steam = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam"); yield return steam;
        var vdf = Path.Combine(steam, "steamapps", "libraryfolders.vdf");
        if (File.Exists(vdf)) foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"([^\"]+)\"")) yield return m.Groups[1].Value.Replace(@"\\", @"\");
        foreach (var d in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady)) yield return Path.Combine(d.RootDirectory.FullName, "SteamLibrary");
    }

    public static IEnumerable<string> Games() => Libraries().Distinct(StringComparer.OrdinalIgnoreCase).Select(l => Path.Combine(l, "steamapps", "common"))
        .Where(Directory.Exists).SelectMany(c => { try { return Directory.GetDirectories(c, "KINGDOM HEARTS*"); } catch { return Array.Empty<string>(); } });

    public static string FromPanacea(string game)
    {
        try
        {
            var m = Regex.Match(File.ReadAllText(Path.Combine(game, "panacea_settings.txt")), @"(?m)^mod_path=(.+?)[\\/]*\s*$");
            return m.Success ? Path.GetDirectoryName(m.Groups[1].Value.Trim()) : null;
        }
        catch { return null; }
    }

    public static string Find()
    {
        foreach (var g in Games()) if (FromPanacea(g) is { } o && Good(o)) return Path.GetFullPath(o);
        var places = new[] { Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.UserProfile }.Select(Environment.GetFolderPath)
            .Append(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads")).Concat(DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.RootDirectory.FullName));
        foreach (var p in places.Distinct(StringComparer.OrdinalIgnoreCase))
            try { foreach (var d in Directory.EnumerateDirectories(p, "*openkh*")) if (Good(d)) return d; } catch { }
        return "";
    }

    // Anything picked inside OpenKH's folder will do.
    public static string Climb(string dir)
    {
        for (var d = dir; !string.IsNullOrEmpty(d); d = Path.GetDirectoryName(d)) if (Good(d) && !Path.GetFileName(d).Equals("Apps", StringComparison.OrdinalIgnoreCase)) return d;
        return null;
    }
}

partial class MainForm
{
    public const string OpenKhPage = "https://openkh.dev/";
    static void Web(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    FlowLayoutPanel Simple(string title, string text)
    {
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        page.Controls.Add(new Label { Text = title, Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true });
        page.Controls.Add(new Label { Text = text, AutoSize = true, MaximumSize = new Size(700, 0), Margin = new Padding(3, 6, 3, 16) });
        body.Controls.Add(page); return page;
    }
    Button Go(FlowLayoutPanel page, string text, bool main, Action act)
    {
        var b = new Button { Text = text, AutoSize = true, Height = 40, Padding = new Padding(12, 4, 12, 4), Margin = new Padding(3, 3, 3, 8) };
        if (main) { b.BackColor = Gold; b.FlatStyle = FlatStyle.Flat; }
        b.Click += (_, _) => { try { act(); } catch (Exception e) { Say("That didn't work: " + e.Message, true); } };
        page.Controls.Add(b); return b;
    }

    void BuildSetupPage()
    {
        body.Controls.Clear();
        var page = Simple("Where's your OpenKH?", "Twilight Stud-E-o works with OpenKH's Mods Manager: it uses your mods, your ticks and OpenKH's own patcher. I couldn't find it by myself.\n\n"
            + "Pick OpenKH's folder, the one with OpenKh.Launcher.exe in it. If you don't have OpenKH yet, get it first and go through its setup for Kingdom Hearts II.");
        Go(page, "Pick the folder...", true, PickOpenKh); Go(page, "Get OpenKH (opens openkh.dev)", false, () => Web(OpenKhPage));
        Say("Nothing is changed on your PC until you press Play, Build or Install.");
    }

    void PickOpenKh()
    {
        using var f = new FolderBrowserDialog { Description = "OpenKH's folder", UseDescriptionForTitle = true, ShowNewFolderButton = false };
        if (f.ShowDialog(this) != DialogResult.OK) return;
        var d = Setup.Climb(f.SelectedPath);
        if (d == null) { Say("That isn't OpenKH's folder: there's no OpenKh.Patcher.dll in it or in its Apps folder.", true); return; }
        S.OpenKh = d; S.Save(); Application.Restart();      // OpenKH's parts are loaded at the start, so start again
    }

    // A program of ours that works well with the studio: open it, or get it.
    void BuildPartnerPage(Tool t)
    {
        var page = Simple(t.Name, t.What); var exe = Partner(t);
        if (exe != null)
        {
            Go(page, "Open " + t.Name, true, () => { Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(exe) }); Say("Opened " + t.Name + "."); });
            page.Controls.Add(new Label { Text = "It opens in its own window; closing the studio leaves it running.", AutoSize = true, ForeColor = Color.DimGray });
            return;
        }
        Go(page, "Get it (opens GitHub)", true, () => Web("https://github.com/The-Samurai-edustries/" + t.Folder + "/releases/latest"));
        Go(page, "I have it, let me pick it...", false, () =>
        {
            using var o = new OpenFileDialog { Title = "Pick " + Path.GetFileName(t.Launch), Filter = t.Name + "|" + Path.GetFileName(t.Launch) };
            if (o.ShowDialog(this) != DialogResult.OK) return;
            S.Partners[t.Name] = o.FileName; S.Save(); Show(t);
        });
    }

    string Partner(Tool t)
    {
        if (S.Partners.TryGetValue(t.Name, out var known) && File.Exists(known)) return known;
        var beside = Path.GetDirectoryName(S.Home) ?? S.Home;       // unzipped next to the studio
        return new[] { t.Name, "E-Dustries " + t.Name }.Select(n => Path.Combine(beside, n, t.Launch)).FirstOrDefault(File.Exists);
    }

    void BuildOpenKhPage(Tool t)
    {
        var page = Simple("OpenKH", "The Mods Manager itself. You need it for its first setup, for collections, and for the other Kingdom Hearts games.\n\nIts folder: " + S.OpenKh);
        Go(page, "Open OpenKH", true, () => Launch(t with { Launch = Setup.Starter(S.OpenKh) })); Go(page, "Use another OpenKH folder...", false, PickOpenKh);
    }
}
