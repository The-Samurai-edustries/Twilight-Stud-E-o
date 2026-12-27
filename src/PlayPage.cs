namespace TwilightStudEo;

// The Play page: tick mods, co-op on or off, Play. OpenKH does its part without its window.
partial class MainForm
{
    static List<(string mod, bool on)> draft;   // ticks not built yet survive a visit to another page
    static int look = -1;                        // Player 2's outfit when no P2 mod is ticked; -1 = not read yet

    void BuildPlayPage()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50)); split.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));

        var list = new CheckedListBox { Dock = DockStyle.Fill, CheckOnClick = false, IntegralHeight = false, HorizontalScrollbar = true };
        var left = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, 0, 12, 0) };
        var arrows = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46 };
        Button B(string t, int w) => new() { Text = t, Width = w, Height = 34 };
        var up = B("Up", 60); var down = B("Down", 70); var none = B("Untick all", 100); var reload = B("Reload", 80);
        arrows.Controls.AddRange(new Control[] { up, down, none, reload });
        left.Controls.Add(list); left.Controls.Add(arrows);
        left.Controls.Add(new Label { Text = "Your KH2 mods (the higher one wins)", Dock = DockStyle.Top, Height = 26, Font = new Font(Font, FontStyle.Bold) });

        var right = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        var state = new Label { AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(3, 10, 3, 3) };
        var coop = new CheckBox { Text = "Co-op mod on (two players)", AutoSize = true, Margin = new Padding(3, 8, 3, 10) };
        var cast = new TableLayoutPanel { AutoSize = true, ColumnCount = 2, Margin = new Padding(3, 6, 3, 0) };
        var picks = new Dictionary<string, ComboBox>();
        foreach (var (key, title) in Cast.Roles)
        {
            var box = new ComboBox { Width = 230, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(3, 3, 3, 3) };
            cast.Controls.Add(new Label { Text = title, AutoSize = true, Margin = new Padding(0, 7, 10, 3), Font = key is "Sora" or "P2" ? new Font(Font, FontStyle.Bold) : Font });
            cast.Controls.Add(box); picks[key] = box;
        }
        var play = new Button { Text = "Play", Width = 200, Height = 54, BackColor = Gold, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI", 15f, FontStyle.Bold) };
        var build = new Button { Text = "Build only", Width = 200, Height = 34 };
        var clash = new Label { AutoSize = true, MaximumSize = new Size(380, 0), Margin = new Padding(3, 14, 3, 3) };
        var about = new Label { AutoSize = true, MaximumSize = new Size(380, 0), ForeColor = Color.DimGray, Margin = new Padding(3, 14, 3, 3) };
        right.Controls.AddRange(new Control[] { new Label { Text = "Play", Font = new Font("Segoe UI", 18f, FontStyle.Bold), AutoSize = true }, cast, coop, play, build, state, clash, about });
        split.Controls.Add(left, 0, 0); split.Controls.Add(right, 1, 0);
        body.Controls.Add(split);

        bool filling = false;
        List<string> On() => list.Items.Cast<string>().Where((_, i) => list.GetItemChecked(i)).ToList();
        void Keep() => draft = list.Items.Cast<string>().Select((m, i) => (m, list.GetItemChecked(i))).ToList();
        void Refresh()
        {
            var on = On(); bool same = on.SequenceEqual(Cartridge.Ticked()) && (on.Any(m => Cast.RoleOf(m) == "P2") || look == Cast.IniLook());
            state.Text = $"{on.Count} mod(s) ticked." + (Vanilla.ActiveFiles == 0 ? " Nothing is built, so KH2 would start without mods." : same ? " Same as the last build." : " Changed since the last build.");
            filling = true; coop.Checked = Vanilla.CoopOn; coop.Enabled = Vanilla.CoopOn || Vanilla.CoopParked;
            foreach (var (key, box) in picks)   // the pickers follow the ticks
            {
                var top = on.FirstOrDefault(m => Cast.RoleOf(m) == key);
                box.SelectedItem = box.Items.Cast<Cast.Option>().FirstOrDefault(o => o.Mod == top && (top != null || key != "P2" || o.Look == look)) ?? (box.Items.Count > 0 ? box.Items[0] : null);
            }
            picks["P2"].Enabled = Vanilla.CoopOn; filling = false;
            try
            {
                var s = Cartridge.Shared(on);
                clash.Text = s.Count == 0 ? "" : "Two ticked mods change the same files:\n" + string.Join("\n", s.Take(4).Select(x => $"• {x.Winner} wins over {x.Loser} ({x.Files})")) + (s.Count > 4 ? $"\n• and {s.Count - 4} more pairs" : "");
                clash.ForeColor = Color.DarkGoldenrod;
                var no = Cast.Conflicts(on);
                if (no.Count > 0) { clash.Text = $"These two don't work together:\n• {no[0].Mod}\n• {no[0].With}\n" + clash.Text; clash.ForeColor = Color.Firebrick; }
            }
            catch (Stop e) { clash.Text = e.Message; clash.ForeColor = Color.Firebrick; }
        }
        void Fill(bool fresh)
        {
            filling = true;
            var all = Cartridge.AllMods(); var ticked = Cartridge.Ticked();
            var rows = !fresh && draft != null ? draft.Where(d => all.Contains(d.mod)).ToList() : ticked.Select(m => (m, true)).ToList();
            rows.AddRange(all.Where(m => rows.All(r => r.Item1 != m)).Select(m => (m, false)));
            list.Items.Clear(); foreach (var (m, on) in rows) list.Items.Add(m, on);
            if (fresh || look < 0) look = Cast.IniLook();
            foreach (var (key, box) in picks) { box.Items.Clear(); box.Items.AddRange(Cast.Options(key, all).ToArray()); }
            filling = false; Keep(); Refresh();
        }
        void Move(int d)
        {
            int i = list.SelectedIndex, j = i + d; if (i < 0 || j < 0 || j >= list.Items.Count) return;
            filling = true;
            var it = list.Items[i]; var c = list.GetItemChecked(i);
            list.Items.RemoveAt(i); list.Items.Insert(j, it); list.SetItemChecked(j, c); list.SelectedIndex = j;
            filling = false; Keep(); Refresh();
        }
        async Task<bool> DoBuild()
        {
            var on = On(); split.Enabled = false; Say($"Building {on.Count} mod(s)...");
            try
            {
                Cartridge.Result r;
                try { r = await Task.Run(() => Cartridge.Build(on, false, look)); }
                catch (NeedsGameFiles e)
                {
                    if (MessageBox.Show(this, e.Message + "\n\nOpenKH would build it like that without telling you. Build it anyway?", "Missing game files", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
                    { Say("Not built. Your mods are as they were."); return false; }
                    r = await Task.Run(() => Cartridge.Build(on, true, look));
                }
                Say($"Built {on.Count} mod(s), {r.Files} files, {(r.Warnings.Count == 0 ? "all checked" : r.Warnings.Count + " part(s) left out")}, in {r.Took.TotalSeconds:0.0} s."); return true;
            }
            catch (Stop e) { Say(e.Message, true); clash.Text = e.Message; clash.ForeColor = Color.Firebrick; return false; }
            catch (Exception e) { Say("Didn't build: " + e.Message, true); return false; }
            finally { split.Enabled = true; }
        }
        up.Click += (_, _) => Move(-1); down.Click += (_, _) => Move(1); reload.Click += (_, _) => Fill(true);
        none.Click += (_, _) => { filling = true; for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, false); filling = false; Keep(); Refresh(); };
        list.ItemCheck += (_, _) => { if (!filling) BeginInvoke(() => { Keep(); Refresh(); }); };
        list.SelectedIndexChanged += (_, _) =>
        {
            if (list.SelectedItem is not string m) { about.Text = ""; return; }
            try { var y = Cartridge.Read(m); about.Text = m + "\n" + (y.Description ?? "").Trim(); } catch (Stop e) { about.Text = e.Message; }
        };
        foreach (var (key, box) in picks) box.SelectedIndexChanged += (_, _) =>
        {
            if (filling || box.SelectedItem is not Cast.Option o) return;
            var before = draft.ToList(); int lookBefore = look;
            void Tick(Func<string, bool, bool> want) { filling = true; for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, want((string)list.Items[i], list.GetItemChecked(i))); filling = false; }
            Tick((m, was) => Cast.Wanted(m, key, o.Mod) ?? was);
            if (key == "P2") look = o.Look;
            var no = Cast.Conflicts(On());
            if (no.Count > 0)
            {
                Tick((m, _) => before.Any(b => b.mod == m && b.on)); look = lookBefore;
                Say($"{o.Label} doesn't work with the other player's pick. Change that one first.", true);
            }
            else Say(Cast.Roles.First(r => r.Key == key).Title + ": " + o.Label + ". Press Play when you're ready.");
            Keep(); Refresh();
        };
        coop.CheckedChanged += (_, _) =>
        {
            if (filling) return;
            try { Say(Vanilla.SetCoop(coop.Checked)); } catch (Stop e) { Say(e.Message, true); } catch (Exception e) { Say("Didn't switch: " + e.Message, true); }
            Refresh();
        };
        build.Click += async (_, _) => { if (await DoBuild()) Refresh(); };
        play.Click += async (_, _) =>
        {
            if (!await DoBuild()) return;
            Refresh();
            try { Cartridge.Play(); Say("Built and started KH2. Have fun!"); } catch (Stop e) { Say(e.Message, true); } catch (Exception e) { Say("Couldn't start KH2: " + e.Message, true); }
        };
        Fill(false);
        Say("Pick who's who, then Play: it builds the mods and starts KH2. OpenKH's window can stay closed.");
    }
}
