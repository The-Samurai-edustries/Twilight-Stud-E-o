using System.Diagnostics;

namespace TwilightStudEo;

record Tool(string Name, string What, string Folder, string Launch);

partial class MainForm : Form
{
    static readonly Color Night = Color.FromArgb(28, 34, 64), Gold = Color.FromArgb(217, 180, 74), Ink = Color.FromArgb(233, 236, 255);
    readonly Panel body = new() { Dock = DockStyle.Fill, Padding = new Padding(16) };
    readonly Label status = new() { Dock = DockStyle.Bottom, Height = 26, Padding = new Padding(8, 4, 8, 0), ForeColor = Color.DimGray };
    Settings S => Program.S;

    List<Tool> Tools() => new()
    {
        new("Play", "Tick mods, co-op on or off, Play.", "", ""),
        new("Mods", "Install, update or remove mods. Drop one in.", "", ""),
        new("Package", "Tick mods, pick clash winners, make ONE OpenKH mod.", "", ""),
        new("Vanilla switch", "Turn every mod off or back on, with backups.", "", ""),
        new("Updates", "Is there a newer OpenKH or mod? Tells you; the Mods page updates mods.", "", ""),
        new("Saves", "Back up KH saves, restore one, or make a friend's save load here.", "", ""),
        new("Swap-E", "Swap a KH2 character's battle voice, in every world. Makes a mod for OpenKH.", "Swap-E", "app/Swap-E.exe"),
        new("Station Mast-E-r", "Draw on the stained-glass floors, or put your own face next to the HP bar. Makes a mod for OpenKH.", "Station-Mast-E-r", "app/Station Mast-E-r.exe"),
    };
    IEnumerable<Tool> Pages() => Tools().Concat(S.Links.Select(l => new Tool(l.Name, l.What, l.Folder, l.Launch))).Append(new Tool("OpenKH", "", S.OpenKh, ""));

    public MainForm()
    {
        Text = "Twilight Stud-E-o"; Font = new Font("Segoe UI", 10f); StartPosition = FormStartPosition.CenterScreen;
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        Size = new Size(1100, 680); MinimumSize = new Size(960, 600);
        var menu = new FlowLayoutPanel { Dock = DockStyle.Left, Width = 210, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Night, Padding = new Padding(10), AutoScroll = true };
        menu.Controls.Add(new Label { Text = "Twilight\nStud-E-o", ForeColor = Gold, Font = new Font("Segoe UI", 16f, FontStyle.Bold), AutoSize = true, Margin = new Padding(4, 4, 4, 16) });
        bool ready = Setup.Good(S.OpenKh);
        foreach (var t in Pages())
        {
            var b = new Button { Enabled = ready, Text = t.Name, Width = 180, Height = 40, FlatStyle = FlatStyle.Flat, ForeColor = Ink, BackColor = Night, TextAlign = ContentAlignment.MiddleLeft, Margin = new Padding(4, 3, 4, 3) };
            b.FlatAppearance.BorderColor = Color.FromArgb(60, 70, 120);
            b.Click += (_, _) => Show(t);
            menu.Controls.Add(b);
        }
        Controls.Add(body); Controls.Add(menu); Controls.Add(status); AcceptDrops();
        if (!ready) BuildSetupPage();
        else try { if (!Saves.Backups().Any(b => b.StartsWith(DateTime.Now.ToString("yyyy-MM-dd")))) Saves.BackupNow("daily"); } catch { }
        if (ready && (S.CheckDaily ?? Environment.GetCommandLineArgs().Length == 1) && Updates.DueToday()) Shown += async (_, _) =>
        {
            if (S.CheckDaily == null)
            {
                S.CheckDaily = MessageBox.Show(this, "Look for newer versions once a day?\n\nIt asks GitHub about OpenKH, this studio and the mods you got from GitHub. It only tells you: nothing is downloaded, and nothing about you is sent.", "Twilight Stud-E-o", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
                S.Save(); if (S.CheckDaily == false) return;
            }
            try { var n = (await Updates.CheckAll()).Where(x => x.Newer).Select(x => x.Name).ToList(); if (n.Count > 0) Say("Update available: " + string.Join(", ", n) + ". See Updates (nothing was downloaded)."); }
            catch { }
        };
        string Arg(string name) => Environment.GetCommandLineArgs().SkipWhile(x => x != name).Skip(1).FirstOrDefault();
        dropped = Arg("--open"); var start = dropped != null ? "Mods" : Arg("--page");      // --open <mod>: the Mods page, looking at that mod
        if (Arg("--shot") is { } shot) Shown += async (_, _) =>                               // --shot <png> [--wait seconds]: a picture of the page, then closes (for tests)
        {
            await Task.Delay(int.TryParse(Arg("--wait"), out var w) ? w * 1000 : 2500);
            using var b = new Bitmap(Width, Height); DrawToBitmap(b, new Rectangle(0, 0, Width, Height)); b.Save(shot); Close();
        };
        FormClosed += (_, _) => Install.Cancel();
        if (start == "Setup") BuildSetupPage(); else if (ready) Show(Pages().FirstOrDefault(x => x.Name == start) ?? Tools()[0]);
    }

    void Say(string s, bool bad = false) { status.Text = s; status.ForeColor = bad ? Color.Firebrick : Color.DimGray; }

    void Show(Tool t)
    {
        body.Controls.Clear();
        if (t.Name == "Play") { BuildPlayPage(); return; }
        if (t.Name == "Mods") { BuildModsPage(); return; }
        if (t.Name == "Package") { BuildPackagePage(); return; }
        if (t.Name == "Vanilla switch") { BuildVanillaPage(); return; }
        if (t.Name == "Saves") { BuildSavesPage(); return; }
        if (t.Name == "Updates") { BuildUpdatesPage(); return; }
        if (t.Name is "Swap-E" or "Station Mast-E-r") { BuildPartnerPage(t); return; }
        if (t.Name == "OpenKH") { BuildOpenKhPage(t); return; }
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        page.Controls.Add(new Label { Text = t.Name, Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true });
        page.Controls.Add(new Label { Text = t.What, AutoSize = true, MaximumSize = new Size(700, 0), Margin = new Padding(3, 6, 3, 16) });
        var go = new Button { Text = t.Launch == "" ? "Open folder" : "Open " + t.Name, AutoSize = true, Height = 40, Padding = new Padding(12, 4, 12, 4), BackColor = Gold, FlatStyle = FlatStyle.Flat };
        go.Click += (_, _) => Launch(t);
        page.Controls.Add(go);
        page.Controls.Add(new Label { Text = "It opens in its own window; closing the studio leaves it running.", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 10, 3, 3) });
        body.Controls.Add(page);
    }

    void Launch(Tool t)
    {
        try
        {
            if (!Directory.Exists(t.Folder)) { Say("Can't find " + t.Folder, true); return; }
            var exe = t.Launch == "" ? t.Folder : Path.Combine(t.Folder, t.Launch);
            if (!File.Exists(exe) && !Directory.Exists(exe)) { Say("Can't find " + exe, true); return; }
            Process.Start(new ProcessStartInfo(exe) { UseShellExecute = true, WorkingDirectory = t.Folder });
            Say("Opened " + t.Name + ".");
        }
        catch (Exception e) { Say("Couldn't open " + t.Name + ": " + e.Message, true); }
    }

    // ---------- Updates ----------
    void BuildUpdatesPage()
    {
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        var grid = new DataGridView { Width = 820, Height = 200, ReadOnly = true, AllowUserToAddRows = false, RowHeadersVisible = false, BackgroundColor = Color.White,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
        grid.Columns.Add("n", "What"); grid.Columns.Add("y", "You have"); grid.Columns.Add("l", "Newest on GitHub"); grid.Columns.Add("s", "");
        grid.Columns[0].FillWeight = 34; grid.Columns[1].FillWeight = 22; grid.Columns[2].FillWeight = 28; grid.Columns[3].FillWeight = 22;
        var note = new Label { AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 6, 3, 6) };
        var check = new Button { Text = "Check now", AutoSize = true, Height = 36, BackColor = Gold, FlatStyle = FlatStyle.Flat };
        var open = new Button { Text = "Open the selected one's page", AutoSize = true, Height = 36 };
        List<Updates.Item> items = new();
        async void Run()
        {
            check.Enabled = false; Say("Asking GitHub...");
            try
            {
                items = await Updates.CheckAll(); grid.Rows.Clear();
                foreach (var i in items)
                {
                    int r = grid.Rows.Add(i.Name, i.Yours, i.Latest, i.Newer ? "NEWER ONE OUT" : i.Latest == "couldn't check" ? "?" : "up to date");
                    if (i.Newer) grid.Rows[r].DefaultCellStyle.BackColor = Color.LightGoldenrodYellow;
                    grid.Rows[r].Cells[2].ToolTipText = i.Note;
                }
                Say($"Checked {items.Count}: {items.Count(i => i.Newer)} with something newer. Nothing was downloaded.");
            }
            catch (Exception e) { Say("Couldn't check: " + e.Message, true); }
            check.Enabled = true;
        }
        grid.SelectionChanged += (_, _) => { var i = grid.CurrentRow?.Index ?? -1; note.Text = i >= 0 && i < items.Count ? items[i].Note : ""; };
        check.Click += (_, _) => Run();
        open.Click += (_, _) =>
        {
            var i = grid.CurrentRow?.Index ?? -1; if (i < 0 || i >= items.Count || items[i].Page == "") return;
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(items[i].Page) { UseShellExecute = true });
        };
        var row = new FlowLayoutPanel { AutoSize = true }; row.Controls.AddRange(new Control[] { check, open });
        page.Controls.AddRange(new Control[] {
            new Label { Text = "Updates", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true },
            new Label { AutoSize = true, MaximumSize = new Size(820, 0), Text = "Asks GitHub whether OpenKH, your GitHub-installed mods or KH-ReFined have something newer. It only tells you: it never downloads or installs anything. "
                + "\"Open page\" shows the release in your browser so you can decide. The studio also checks once a day when it opens." },
            row, grid, note,
            new Label { AutoSize = true, MaximumSize = new Size(820, 0), ForeColor = Color.DimGray, Text = "Not checked: LuaBackend (no GitHub page found for it) and mods without a GitHub copy. KH2 itself updates through Steam." } });
        body.Controls.Add(page);
        Run();
    }

    // ---------- Saves ----------
    void BuildSavesPage()
    {
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        Label H(string t) => new() { Text = t, AutoSize = true, Font = new Font("Segoe UI", 12.5f, FontStyle.Bold), Margin = new Padding(3, 14, 3, 4) };
        Label Small(string t) => new() { Text = t, AutoSize = true, MaximumSize = new Size(780, 0), ForeColor = Color.DimGray };
        Button B(string t, bool main = false) { var b = new Button { Text = t, AutoSize = true, Height = 36, Padding = new Padding(8, 2, 8, 2) }; if (main) { b.BackColor = Gold; b.FlatStyle = FlatStyle.Flat; } return b; }
        var now = new Label { AutoSize = true, MaximumSize = new Size(780, 0) };
        var list = new ListBox { Width = 420, Height = 130 };
        var game = new ComboBox { Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
        foreach (var n in Saves.Names) game.Items.Add(Saves.Label(n)); game.SelectedIndex = 0;
        var backup = B("Back up now", true); var restore = B("Restore this game from the picked backup");
        var mk = B("Make a friend's save mine..."); var put = B("Put a save in place...");
        void Refresh()
        {
            try
            {
                var f = Saves.Folder();
                now.Text = "Your saves: " + string.Join("   ", Saves.Names.Where(n => File.Exists(Path.Combine(f, n)))
                    .Select(n => $"{Saves.Label(n)} {File.GetLastWriteTime(Path.Combine(f, n)):MMM d, h:mm tt}"));
            }
            catch (Stop e) { now.Text = e.Message; }
            list.Items.Clear(); foreach (var b in Saves.Backups()) list.Items.Add(new Saved(b));
            if (list.Items.Count > 0) list.SelectedIndex = 0;
        }
        void Do(Func<string> f) { try { Say(f()); } catch (Stop e) { Say(e.Message, true); } catch (Exception e) { Say("Didn't work: " + e.Message, true); } Refresh(); }
        backup.Click += (_, _) => Do(() => Saves.BackupNow("by hand"));
        restore.Click += (_, _) =>
        {
            if (list.SelectedItem is not Saved { Folder: var b }) return;
            var n = Saves.Names[game.SelectedIndex];
            if (MessageBox.Show(this, $"Replace your {Saves.Label(n)} save (all its slots) with the one from\n{new Saved(b)}?\n\nYour current one is backed up first.", "Restore", MessageBoxButtons.OKCancel) == DialogResult.OK)
                Do(() => Saves.Restore(b, n));
        };
        mk.Click += (_, _) =>
        {
            using var o = new OpenFileDialog { Title = "Pick the friend's save (for example KHIIFM_WW.png)", Filter = "KH save|*.png" };
            if (o.ShowDialog(this) != DialogResult.OK) return;
            using var s = new SaveFileDialog { Title = "Save the fixed copy (keep the same file name)", FileName = Path.GetFileName(o.FileName), Filter = "KH save|*.png",
                InitialDirectory = Directory.CreateDirectory(Path.Combine(Program.S.Home, "backups", "friend saves")).FullName };
            if (s.ShowDialog(this) != DialogResult.OK) return;
            if (string.Equals(Path.GetFullPath(s.FileName), Path.GetFullPath(o.FileName), StringComparison.OrdinalIgnoreCase)) { Say("Pick a different place for the copy, so the friend's file stays as it was.", true); return; }
            Do(() => Saves.MakeMine(o.FileName, s.FileName));
        };
        put.Click += (_, _) =>
        {
            using var o = new OpenFileDialog { Title = "Pick the save to use (already made yours)", Filter = "KH save|*.png" };
            if (o.ShowDialog(this) != DialogResult.OK) return;
            if (MessageBox.Show(this, $"Replace your {Path.GetFileName(o.FileName)} (all its slots) with this file?\n\nYour current one is backed up first.", "Put in place", MessageBoxButtons.OKCancel) == DialogResult.OK)
                Do(() => Saves.PutInPlace(o.FileName));
        };
        var r1 = new FlowLayoutPanel { AutoSize = true }; r1.Controls.Add(backup);
        var r2 = new FlowLayoutPanel { AutoSize = true }; r2.Controls.AddRange(new Control[] { new Label { Text = "Game", AutoSize = true, Margin = new Padding(3, 9, 3, 3) }, game, restore });
        var r3 = new FlowLayoutPanel { AutoSize = true }; r3.Controls.AddRange(new Control[] { mk, put });
        page.Controls.AddRange(new Control[] {
            new Label { Text = "Saves", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true }, now, r1,
            Small("The studio also backs up all KH saves once a day when it opens, and before every restore. It keeps the newest 25."),
            H("Restore"), list, r2,
            H("A friend's save"),
            Small("A save from another Steam account is wiped as \"corrupted\". Make it yours first (this makes a new file and leaves theirs alone), then put it in place. "
                + "Have friends send the file from their own PC, not over Parsec, or you'll get your own file."),
            r3,
            Small("Steam Cloud keeps these saves too. After a restore, if Steam asks which save to keep, pick the one on this PC.") });
        body.Controls.Add(page);
        Refresh();
    }

    // ---------- Vanilla switch ----------
    void BuildVanillaPage()
    {
        var page = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        var state = new Label { AutoSize = true, Font = new Font("Segoe UI", 16f, FontStyle.Bold), Margin = new Padding(3, 0, 3, 8) };
        var detail = new Label { AutoSize = true, MaximumSize = new Size(760, 0), Margin = new Padding(3, 0, 3, 14) };
        var row = new FlowLayoutPanel { AutoSize = true };
        var van = new Button { Text = "Go vanilla", AutoSize = true, Height = 40, Padding = new Padding(10, 4, 10, 4), BackColor = Gold, FlatStyle = FlatStyle.Flat };
        var mod = new Button { Text = "Back to modded", AutoSize = true, Height = 40, Padding = new Padding(10, 4, 10, 4) };
        var chk = new Button { Text = "Check game files", AutoSize = true, Height = 40, Padding = new Padding(10, 4, 10, 4) };
        row.Controls.AddRange(new Control[] { van, mod, chk });
        var how = new Label { AutoSize = true, MaximumSize = new Size(760, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 16, 3, 3), Text =
            "How it works: OpenKH's Build makes one folder of modded files, and the game loads it when it starts. Go vanilla parks that folder "
            + "under another name, so the game starts untouched. Nothing is deleted, and your ticks in OpenKH stay as they are. "
            + "The KH2 co-op mod sits in the game's own folder, so its loader file is parked the same way. "
            + "Back to modded puts both back. Pressing Build in OpenKH also turns mods back on. Close KH2 before switching. "
            + "Backups of OpenKH's tick list go in this program's backups folder before every switch and every package." };
        void Refresh()
        {
            bool v = Vanilla.IsVanilla;
            state.Text = v ? "Vanilla: no mods load" : Vanilla.ActiveFiles == 0 ? "Half modded: only the co-op mod loads" : "Modded: mods load";
            state.ForeColor = v ? Color.SeaGreen : Color.DarkGoldenrod;
            detail.Text = $"{Vanilla.ActiveFiles} modded files in use, {Vanilla.ParkedFiles} parked.\n{Vanilla.CoopNote}\n{Vanilla.LuaNote()}";
            van.Enabled = !v; mod.Enabled = Vanilla.CanGoBack; van.BackColor = van.Enabled ? Gold : Color.Gainsboro;
        }
        bool KhRunning() => System.Diagnostics.Process.GetProcessesByName("KINGDOM HEARTS II FINAL MIX").Length > 0;
        void Do(Func<string> f)
        {
            if (KhRunning()) { Say("Close KH2 first: the game is running.", true); return; }
            try { Say(f()); } catch (Stop e) { Say(e.Message, true); } catch (Exception e) { Say("Didn't switch: " + e.Message, true); }
            Refresh();
        }
        van.Click += (_, _) => Do(Vanilla.GoVanilla);
        mod.Click += (_, _) => Do(Vanilla.BackToModded);
        chk.Click += (_, _) => { try { Say(Vanilla.CheckGame()); } catch (Exception e) { Say("Couldn't check: " + e.Message, true); } };
        page.Controls.AddRange(new Control[] { new Label { Text = "Vanilla switch", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true }, state, detail, row, how });
        body.Controls.Add(page);
        Refresh();
    }

    // ---------- Package ----------
    readonly CheckedListBox mods = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false };
    readonly DataGridView grid = new() { Dock = DockStyle.Fill, AllowUserToAddRows = false, AllowUserToDeleteRows = false, RowHeadersVisible = false, AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill, SelectionMode = DataGridViewSelectionMode.FullRowSelect };
    readonly TextBox name = new() { Width = 260 };
    readonly Label info = new() { Dock = DockStyle.Top, Height = 66, Padding = new Padding(3, 6, 3, 0), ForeColor = Color.DimGray };
    Project proj; List<Clash> clashes = new();

    void BuildPackagePage()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330)); split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
        var lt = new Label { Text = "Mods in OpenKH (top wins)", Dock = DockStyle.Top, Height = 26, Font = new Font(Font, FontStyle.Bold) };
        var arrows = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46 };
        var up = new Button { Text = "Up", Width = 70, Height = 34 }; var down = new Button { Text = "Down", Width = 70, Height = 34 }; var refresh = new Button { Text = "Refresh", Width = 90, Height = 34 };
        up.Click += (_, _) => MoveMod(-1); down.Click += (_, _) => MoveMod(1); refresh.Click += (_, _) => FillMods();
        arrows.Controls.AddRange(new Control[] { up, down, refresh });
        left.Controls.Add(mods); left.Controls.Add(arrows); left.Controls.Add(lt);
        mods.ItemCheck += (_, _) => BeginInvoke(() => { SaveChoice(); Invalidate(); proj = null; grid.Rows.Clear(); });

        var right = new Panel { Dock = DockStyle.Fill };
        var top = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true };
        name.Text = S.PackageName;
        var check = new Button { Text = "Check clashes", AutoSize = true, Height = 34 };
        var build = new Button { Text = "Build and put in OpenKH", AutoSize = true, Height = 34, BackColor = Gold, FlatStyle = FlatStyle.Flat };
        var friend = new Button { Text = "Make friend zip", AutoSize = true, Height = 34 };
        check.Click += (_, _) => Check(); build.Click += (_, _) => Build(); friend.Click += (_, _) => Friend();
        top.Controls.AddRange(new Control[] { new Label { Text = "Package name", AutoSize = true, Margin = new Padding(3, 8, 3, 3) }, name, check, build, friend });
        grid.BackgroundColor = Color.White; grid.Columns.Add("file", "Game file"); grid.Columns.Add("kind", "Kind");
        var win = new DataGridViewComboBoxColumn { Name = "win", HeaderText = "Winner (pick)", FlatStyle = FlatStyle.Flat };
        grid.Columns.Add(win);
        grid.Columns[0].FillWeight = 55; grid.Columns[1].FillWeight = 20; grid.Columns[2].FillWeight = 25;
        grid.DataError += (_, e) => e.ThrowException = false;
        grid.CurrentCellDirtyStateChanged += (_, _) => { if (grid.IsCurrentCellDirty) grid.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        var allRow = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46 };
        var allBtn = new Button { Text = "Give every pick to the selected row's winner", AutoSize = true, Height = 34 };
        allBtn.Click += (_, _) => { var v = grid.CurrentRow?.Cells["win"].Value; if (v == null) return; foreach (DataGridViewRow r in grid.Rows) if (((DataGridViewComboBoxCell)r.Cells["win"]).Items.Contains(v)) r.Cells["win"].Value = v; };
        allRow.Controls.Add(allBtn);
        right.Controls.Add(grid); right.Controls.Add(allRow); right.Controls.Add(info); right.Controls.Add(top);
        info.Text = "Tick mods on the left, then Check clashes. Nothing in OpenKH changes until you Build, and then only a new mod is added: nothing gets ticked, unticked or deleted.";

        split.Controls.Add(left, 0, 0); split.Controls.Add(right, 1, 0);
        body.Controls.Add(split);
        FillMods();
    }

    void FillMods()
    {
        var all = Package.ModFolders().Where(m => !Package.IsOurPackage(m)).ToList();
        var order = S.Order.Where(all.Contains).Concat(all.Where(m => !S.Order.Contains(m))).ToList();
        mods.Items.Clear();
        foreach (var m in order) mods.Items.Add(m, S.Ticked.Contains(m));
        Say(all.Count + " mods found in " + S.ModsDir);
    }

    void MoveMod(int d)
    {
        int i = mods.SelectedIndex, j = i + d; if (i < 0 || j < 0 || j >= mods.Items.Count) return;
        var it = mods.Items[i]; var c = mods.GetItemChecked(i);
        mods.Items.RemoveAt(i); mods.Items.Insert(j, it); mods.SetItemChecked(j, c); mods.SelectedIndex = j;
        SaveChoice(); proj = null; grid.Rows.Clear();
    }

    void SaveChoice()
    {
        S.Order = mods.Items.Cast<string>().ToList(); S.Ticked = mods.CheckedItems.Cast<string>().ToList(); S.PackageName = name.Text; S.Save();
    }

    List<string> Chosen() => mods.Items.Cast<string>().Where(m => mods.CheckedItems.Contains(m)).ToList();

    void Check()
    {
        SaveChoice(); grid.Rows.Clear();
        try
        {
            proj = Package.Open(name.Text, Chosen()); clashes = proj.Scan();
            foreach (var c in clashes.Where(c => c.NeedsPick))
            {
                int r = grid.Rows.Add(c.Target, c.Kind);
                var cell = (DataGridViewComboBoxCell)grid.Rows[r].Cells["win"];
                foreach (var m in c.Mods) cell.Items.Add(m);
                if (proj.Picks.TryGetValue(c.Target, out var p) && c.Mods.Contains(p)) cell.Value = p;
                grid.Rows[r].Cells[0].ToolTipText = c.Note;
            }
            int need = clashes.Count(c => c.NeedsPick), share = clashes.Count - need;
            info.Text = need == 0 ? $"No clashes to pick. {share} file(s) are changed by more than one mod in different parts, and both changes stay."
                                  : $"{need} file(s) need a winner. Hover a file for why. {share} more can keep both mods' changes.";
            Say("Checked " + Chosen().Count + " mods.");
        }
        catch (Stop e) { proj = null; Say(e.Message, true); info.Text = e.Message; }
        catch (Exception e) { proj = null; Say("Couldn't read the mods: " + e.Message, true); }
    }

    // Picks from the grid; null (and a message) if one is missing.
    Dictionary<string, string> Picks()
    {
        if (proj == null) { Check(); if (proj == null) return null; }
        var picks = new Dictionary<string, string>();
        foreach (DataGridViewRow r in grid.Rows)
        {
            if (r.Cells["win"].Value is not string w) { Say("Pick a winner for every file first (" + r.Cells[0].Value + ").", true); return null; }
            picks[(string)r.Cells[0].Value] = w;
        }
        return picks;
    }

    void Friend()
    {
        var picks = Picks(); if (picks == null) return;
        var chosen = Chosen();
        var bad = chosen.Where(FriendZip.Blocked).ToList();
        if (bad.Count > 0) { Say("Never in a friend zip (marked private, or on your never-share list): " + string.Join(", ", bad) + ". Untick it first.", true); return; }
        var others = chosen.Where(m => !FriendZip.OursMod(m)).ToList();
        if (others.Count > 0 && MessageBox.Show(this, "These aren't yours:\n\n" + string.Join("\n", others.Select(m => "  " + m + (FriendZip.Author(m) == "" ? "" : "  (by " + FriendZip.Author(m) + ")")))
                + "\n\nOnly send someone else's mod if its maker said that's OK.\nHas every maker said OK?", "Someone else's mods", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        { Say("No zip made. Untick the mods that aren't yours, or ask their makers first."); return; }
        try
        {
            proj.SavePicks(picks);
            var zip = FriendZip.Make(proj.Build(false), name.Text, chosen);
            Say($"Friend zip made: {Path.GetFileName(zip)} ({new FileInfo(zip).Length / 1024 / 1024.0:0.0} MB). Install steps are inside it. Nothing in OpenKH changed.");
            System.Diagnostics.Process.Start("explorer.exe", "/select,\"" + zip + "\"");
        }
        catch (Stop e) { Say(e.Message, true); }
        catch (Exception e) { Say("Zip failed: " + e.Message, true); }
    }

    void Build()
    {
        var picks = Picks(); if (picks == null) return;
        try
        {
            proj.SavePicks(picks);
            var built = proj.Build(false);
            var dst = Package.PutInOpenKh(built, name.Text);
            Say("Done: " + Path.GetFileName(dst) + " is in OpenKH. Tick only it there (untick the mods inside it), then Build and Run.");
            MessageBox.Show(this, "Added to OpenKH as \"" + Path.GetFileName(dst) + "\".\n\nIn OpenKH: tick only this one (untick the mods it contains), then Build and Run.\nNothing else was ticked, unticked or deleted.", "Twilight Stud-E-o");
        }
        catch (Stop e) { Say(e.Message, true); }
        catch (Exception e) { Say("Build failed: " + e.Message, true); }
    }
}
