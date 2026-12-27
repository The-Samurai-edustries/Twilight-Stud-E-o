namespace TwilightStudEo;

// The Mods page: drop a mod in, see what it is, install it. And update, remove or put back the ones you have.
partial class MainForm
{
    string dropped;      // a file dropped on another page: the Mods page opens with it

    void BuildModsPage()
    {
        var page = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        Button B(string t, bool main = false) { var b = new Button { Text = t, AutoSize = true, Height = 34, Padding = new Padding(8, 2, 8, 2) }; if (main) { b.BackColor = Gold; b.FlatStyle = FlatStyle.Flat; } return b; }

        // left: what you have
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
        var list = new ListView { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, HideSelection = false, MultiSelect = false, HeaderStyle = ColumnHeaderStyle.Nonclickable, ShowItemToolTips = true };
        list.Columns.Add("Mod", 280); list.Columns.Add("", 90);
        var show = new CheckBox { Text = "Show removed ones", AutoSize = true, Margin = new Padding(8, 9, 3, 3) };
        var update = B("Update"); var remove = B("Remove"); var folder = B("Open folder");
        var row = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 84 }; row.Controls.AddRange(new Control[] { update, remove, folder, show });
        var head = new Label { Dock = DockStyle.Top, Height = 26, Font = new Font(Font, FontStyle.Bold) };
        left.Controls.Add(list); left.Controls.Add(row); left.Controls.Add(head);
        list.Resize += (_, _) => list.Columns[0].Width = Math.Max(120, list.ClientSize.Width - 92);

        // right: something new
        var right = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        var zone = new Label { Text = "Drop a mod here\nzip, kh2pcpatch, rar, 7z or a folder", Width = 390, Height = 88, TextAlign = ContentAlignment.MiddleCenter, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.FromArgb(246, 243, 230), Cursor = Cursors.Hand };
        var link = new TextBox { Width = 288, Margin = new Padding(3, 5, 3, 3) }; var look = B("Look");
        var linkRow = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0) }; linkRow.Controls.AddRange(new Control[] { link, look });
        Label L(Color c, float size = 0, bool bold = false) => new() { AutoSize = true, MaximumSize = new Size(385, 0), ForeColor = c, Margin = new Padding(3, 6, 3, 0), UseMnemonic = false, Font = size > 0 || bold ? new Font("Segoe UI", size > 0 ? size : 10f, bold ? FontStyle.Bold : FontStyle.Regular) : Font };
        var title = L(Color.Black, 13f, true); var by = L(Color.DimGray); var warn = L(Color.Firebrick); var notes = L(Color.DarkGoldenrod); var about = L(Color.Black);
        var install = B("Install", true); var tick = B("Install and tick it", true); var no = B("Never mind");
        var yes = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 10, 0, 0), Visible = false }; yes.Controls.AddRange(new Control[] { tick, install, no });
        right.Controls.AddRange(new Control[] { new Label { Text = "Add a mod", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true }, zone, new Label { Text = "Or a GitHub mod: its link, or author/mod", AutoSize = true, ForeColor = Color.DimGray, Margin = new Padding(3, 10, 3, 0) }, linkRow, title, by, yes, warn, notes, about });
        page.Controls.Add(left, 0, 0); page.Controls.Add(right, 1, 0); body.Controls.Add(page);

        List<Install.Found> found = new();
        void Clear() { found = new(); title.Text = by.Text = warn.Text = notes.Text = about.Text = ""; Tidy(); yes.Visible = false; }
        void Tidy() { foreach (var l in new[] { title, by, warn, notes, about }) l.Visible = l.Text != ""; }      // an empty label still takes a line
        void Fill(string pick = null)
        {
            list.Items.Clear();
            if (show.Checked)
            {
                var gone = Install.Kept(); head.Text = $"Removed or replaced ({gone.Count}), nothing is deleted";
                foreach (var g in gone) list.Items.Add(new ListViewItem(new[] { g.Name, g.When.ToString("MMM d, h:mm tt") }) { Tag = g });
            }
            else
            {
                var all = Install.All(); head.Text = $"Your KH2 mods ({all.Count})";
                foreach (var m in all) list.Items.Add(new ListViewItem(new[] { m.Name, m.Ticked ? "ticked" : "" }) { Tag = m, Selected = m.Name == pick, ToolTipText = m.Title + (m.Author == "" ? "" : "\nby " + m.Author) });
            }
            remove.Text = show.Checked ? "Put it back" : "Remove"; Buttons();
            if (list.SelectedItems.Count > 0) list.SelectedItems[0].EnsureVisible();
        }
        void Buttons()
        {
            var t = list.SelectedItems.Count > 0 ? list.SelectedItems[0].Tag : null;
            remove.Enabled = folder.Enabled = t != null; update.Enabled = t is Install.Mine { FromGitHub: true };
        }
        // Runs slow work off the window, and says what went wrong in the bar below.
        async Task<bool> Work(string doing, Action act)
        {
            page.Enabled = false; Say(doing); Cursor = Cursors.WaitCursor;
            try { await Task.Run(act); return true; }
            catch (Stop e) { Say(e.Message, true); warn.Text = e.Message; Tidy(); return false; }
            catch (Exception e) { Say("That didn't work: " + e.Message, true); warn.Text = e.Message; Tidy(); return false; }
            finally { page.Enabled = true; Cursor = Cursors.Default; }
        }
        void Tell(string s) { try { BeginInvoke(() => Say(s)); } catch (InvalidOperationException) { } }
        void ShowFound()
        {
            var f = found[0]; bool many = found.Count > 1;
            title.Text = many ? $"{found.Count} mods" : f.Title;
            by.Text = many ? string.Join("\n", found.Select(x => x.Title)) : (f.Author == "" ? "" : "by " + f.Author + "   ") + (f.Files > 0 ? $"{f.Files} files, " : "") + (f.Bytes > 0 ? Install.Size(f.Bytes) : "") + (f.Kind == "GitHub" ? "   from GitHub, not downloaded yet" : "");
            string List(Func<Install.Found, List<string>> of) => string.Join("\n", found.SelectMany(x => of(x).Select(n => "• " + (many ? x.Name + ": " : "") + n)));
            warn.Text = List(x => x.Warnings); notes.Text = List(x => x.Notes); about.Text = many ? "" : f.About.Length > 600 ? f.About[..600] + "..." : f.About;
            install.Text = f.Kind == "GitHub" ? "Get it" : f.Replaces && !many ? "Replace" : "Install"; tick.Text = f.Kind == "GitHub" ? "Get it and tick it" : install.Text + (many ? " and tick them" : " and tick it");
            Tidy(); yes.Visible = true; Say("Nothing is installed yet. Have a look, then pick.");
        }
        async Task Take(string t)      // a file, a folder or a GitHub mod
        {
            Clear(); t = t.Trim().Trim('"'); if (t == "") return; List<Install.Found> r = null; bool here = File.Exists(t) || Directory.Exists(t);
            if (await Work(here ? "Looking inside " + Path.GetFileName(t) + "..." : "Asking GitHub...", () => r = here ? Install.LookAt(t) : new() { Install.LookAtGitHub(t).GetAwaiter().GetResult() })) { found = r; ShowFound(); }
        }
        async Task Put(bool on)
        {
            var now = found; if (now.Count == 0) return; var done = new List<string>();
            bool ok = await Work("Installing...", () => { foreach (var f in now) { Install.Fetch(f, Tell); Install.PutIn(f); done.Add(f.Name); } Install.Cancel(); });
            if (on && done.Count > 0)
            {
                var rows = draft ?? Cartridge.Ticked().Select(m => (mod: m, on: true)).ToList(); rows.RemoveAll(r => done.Contains(r.mod));
                rows.InsertRange(0, done.Select(d => (d, true))); draft = rows;      // on top: it wins
            }
            if (done.Count > 0) { show.Checked = false; Fill(done[0]); }
            if (!ok) return;
            Clear(); link.Text = "";
            title.Text = "Installed: " + string.Join(", ", done); Say(on ? "Installed and ticked. Go to Play to build it in." : "Installed, not ticked yet.");
            about.Text = on ? "It's at the top of your list on the Play page. Press Play there to use it." : "Tick it on the Play page when you want to use it."; Tidy();
        }

        zone.Click += async (_, _) => { using var d = new OpenFileDialog { Filter = "Mods|*.zip;*.kh2pcpatch;*.rar;*.7z|Everything|*.*", Title = "Pick a mod" }; if (d.ShowDialog(this) == DialogResult.OK) await Take(d.FileName); };
        look.Click += async (_, _) => await Take(link.Text);
        link.KeyDown += (_, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; look.PerformClick(); } };
        install.Click += async (_, _) => await Put(false); tick.Click += async (_, _) => await Put(true);
        no.Click += (_, _) => { Clear(); Install.Cancel(); Say("Nothing was installed."); };
        show.CheckedChanged += (_, _) => Fill(); list.SelectedIndexChanged += (_, _) => Buttons();
        folder.Click += (_, _) => { var d = list.SelectedItems[0].Tag is Install.Gone g ? g.Folder : Cartridge.DirOf(((Install.Mine)list.SelectedItems[0].Tag).Name); System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(d) { UseShellExecute = true }); };
        remove.Click += async (_, _) =>
        {
            if (list.SelectedItems[0].Tag is Install.Gone g) { if (await Work("Putting it back...", () => Install.PutBack(g))) { show.Checked = false; Fill(g.Name); Say(g.Name + " is back."); } return; }
            var m = (Install.Mine)list.SelectedItems[0].Tag;
            if (MessageBox.Show(this, $"Remove {m.Name}?\n\nIt isn't deleted: \"Show removed ones\" has it, and you can put it back." + (m.Ticked ? "\nKH2 keeps using it until your next build." : ""), "Remove a mod", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            if (await Work("Removing...", () => Install.Remove(m.Name))) { Fill(); Say(m.Name + " is out of the list. You can put it back any time."); }
        };
        update.Click += async (_, _) =>
        {
            var m = (Install.Mine)list.SelectedItems[0].Tag; List<string> news = null; warn.Text = "";
            if (!await Work("Asking GitHub about " + m.Name + "...", () => news = Install.News(m.Name, Tell))) return;
            if (news.Count == 0) { Say(m.Name + " is up to date."); return; }
            if (MessageBox.Show(this, $"{m.Name} has {(news.Count >= 50 ? "50 or more" : news.Count)} change(s):\n\n" + string.Join("\n", news.Take(12)) + (news.Count > 12 ? "\n..." : "") + "\n\nUpdate it?", "Update a mod", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) { Say("Not updated."); return; }
            if (await Work("Updating " + m.Name + "...", () => Install.Update(m.Name, Tell))) { Fill(m.Name); Say(m.Name + " is updated. Build again on the Play page to use it."); }
        };
        Fill(); Say("Drop a mod anywhere in this window. You see what's in it before anything is installed.");
        if (dropped != null) { var d = dropped; dropped = null; if (IsHandleCreated) BeginInvoke(async () => await Take(d)); else Shown += async (_, _) => await Take(d); }   // the window isn't there yet when a mod comes with the start
    }

    // A file dropped anywhere in the window goes to the Mods page.
    void AcceptDrops()
    {
        AllowDrop = true;
        DragEnter += (_, e) => e.Effect = e.Data.GetDataPresent(DataFormats.FileDrop) && body.Enabled ? DragDropEffects.Copy : DragDropEffects.None;
        DragDrop += (_, e) =>
        {
            if (e.Data.GetData(DataFormats.FileDrop) is not string[] { Length: > 0 } f) return;
            dropped = f[0]; Show(Tools().First(t => t.Name == "Mods")); if (f.Length > 1) Say("One at a time: I took " + Path.GetFileName(f[0]) + ".");
        };
    }
}
