// Main window: aircraft and presets on the left, name, missions and stations in the middle, weapons of the selected station on the right.
// "work" is the preset being edited (a copy), "origin" what it was loaded from; nothing is written before Save.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace LoadoutManager
{
    public class MainForm : FramedForm, IMessageFilter
    {
        const int Gap = 10, Top_ = 86, LeftW = 290, RightW = 390, Foot = 40; const string AppName = "DCS Loadout Manager", HookName = "LoadoutManagerExport.lua";
        readonly string baseDir = AppDomain.CurrentDomain.BaseDirectory; readonly Settings settings; bool stopped; string dcs = "", saved = ""; Manifest appUpdate;
        Catalog catalog; PresetStore store; Pictures pictures; Aircraft aircraft; Preset origin, work; int station = -1; Weapon choice; bool filling;
        Func<string, string, string[], int> ask;                               // question dialog; the tests put their own in

        readonly Header header = new Header(); readonly RoundButton saveBtn = new RoundButton("Save", true), undoBtn = new RoundButton("Undo changes", false), updateBtn = new RoundButton("Update", true); readonly MiniToggle autoCheck = new MiniToggle("Check for updates on start");
        readonly RoundPanel left = new RoundPanel(), middle = new RoundPanel(), right = new RoundPanel(), foot = new RoundPanel(), namePanel = new RoundPanel(), searchPanel = new RoundPanel(), infoBox = new RoundPanel(), listBox = new RoundPanel();
        readonly DropButton craftBtn = new DropButton(); readonly RoundPanel craftPanel = new RoundPanel(), craftSearchPanel = new RoundPanel(); readonly TextBox craftSearch = new TextBox(); readonly ItemList craftList = new ItemList();
        readonly ItemList presets = new ItemList(); readonly RoundButton newBtn = new RoundButton("New", false), copyBtn = new RoundButton("Duplicate", false), delBtn = new RoundButton("Delete", false);
        readonly Label nameLabel = new Label(), missionLabel = new Label(), sumLabel = new Label(), stationLabel = new Label(), riskLabel = new Label(), status = new Label(); readonly TextBox name = new TextBox(), search = new TextBox();
        readonly MissionChips chips = new MissionChips(); readonly StationView view = new StationView(); readonly ItemList weapons = new ItemList(); readonly InfoPanel info = new InfoPanel();
        readonly MiniToggle risk = new MiniToggle("All weapons of this aircraft on every station"), yolo = new MiniToggle("YOLO mode: every weapon in the game"); readonly RoundButton mountBtn = new RoundButton("Mount", true), bothBtn = new RoundButton("Both sides", false), clearBtn = new RoundButton("Empty", false);
        readonly RoundButton dataBtn = new RoundButton("Read data from DCS...", false), backupBtn = new RoundButton("Backups", false), folderBtn = new RoundButton("Folders...", false);

        public MainForm()
        {
            Text = AppName; ClientSize = new Size(1400, 860); MinimumSize = new Size(1180, 700); StartPosition = FormStartPosition.CenterScreen; KeyPreview = true;
            settings = new Settings(Path.Combine(baseDir, "settings.ini")); Log.FilePath = Path.Combine(baseDir, "update.log"); RestoreWindow();
            ask = delegate(string t, string s, string[] b) { using (AskDialog d = new AskDialog(t, s, b)) { d.ShowDialog(this); return d.Answer; } };
            dcs = settings.Get("DcsPath", ""); if (!DcsLocator.IsDcs(dcs)) dcs = DcsLocator.Find() ?? ""; saved = settings.Get("SavedGames", ""); if (saved.Length == 0 || !Directory.Exists(saved)) saved = FindSaved();
            BuildHeader(); BuildLeft(); BuildMiddle(); BuildRight(); BuildFoot();
            Controls.AddRange(new Control[] { craftPanel, left, middle, right, foot, header }); SelfUpdate.CleanupOld(Application.ExecutablePath);
            LoadAll(settings.Get("Aircraft", "A-10C_2"), settings.Get("Preset", "")); Arrange();
        }

        static string FindSaved()
        {
            try
            {
                string g = Convert.ToString(Microsoft.Win32.Registry.GetValue("HKEY_CURRENT_USER\\Software\\Microsoft\\Windows\\CurrentVersion\\Explorer\\User Shell Folders", "{4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4}", "")); g = Environment.ExpandEnvironmentVariables(g);
                foreach (string root in new string[] { g, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Saved Games") }) foreach (string n in new string[] { "DCS", "DCS.openbeta" }) if (root.Length > 0 && Directory.Exists(Path.Combine(root, n))) return Path.Combine(root, n);
            }
            catch { }
            return "";
        }

        // ---- building the window

        static void Field(RoundPanel p, TextBox t, string cue, float size)
        {
            p.Fill = Theme.Field; p.Radius = 14; p.Padding = new Padding(12, 6, 12, 4); t.BorderStyle = BorderStyle.None; t.BackColor = Theme.Field; t.ForeColor = Theme.Text; t.Font = new Font("Segoe UI", size); t.Dock = DockStyle.Fill; p.Controls.Add(t);
            t.HandleCreated += delegate { Theme.Cue(t, cue); }; p.MouseDown += delegate { t.Focus(); };
        }
        static void Caption(Label l, string text) { l.Text = text; l.AutoSize = false; l.UseMnemonic = false; l.ForeColor = Theme.Dim; l.BackColor = Theme.Panel; l.Font = new Font("Segoe UI Semibold", 8f); }

        void BuildHeader()
        {
            header.Radius = CornerRadius; header.Size = new Size(ClientSize.Width - 2, 74); header.Dock = DockStyle.Top; int w = header.Width; AnchorStyles tr = AnchorStyles.Top | AnchorStyles.Right;
            CaptionButton min = new CaptionButton("min"), max = new CaptionButton("max"), close = new CaptionButton("close"); close.Location = new Point(w - 46, 10); max.Location = new Point(w - 82, 10); min.Location = new Point(w - 118, 10);
            min.Click += delegate { WindowState = FormWindowState.Minimized; }; max.Click += delegate { ToggleMax(); }; close.Click += delegate { Close(); }; header.DoubleClicked += delegate { ToggleMax(); };
            autoCheck.BackColor = Theme.Panel; autoCheck.On = settings.GetBool("CheckForUpdates", true); autoCheck.Location = new Point(w - autoCheck.Width - 14, 44); autoCheck.Changed += delegate { settings.Set("CheckForUpdates", autoCheck.On ? "true" : "false"); settings.Save(); };
            undoBtn.Bounds = new Rectangle(w - 252, 11, 118, 30); saveBtn.Bounds = new Rectangle(w - 352, 11, 94, 30); updateBtn.Bounds = new Rectangle(w - 512, 11, 150, 30); updateBtn.Visible = false;
            saveBtn.Click += delegate { Save(); }; undoBtn.Click += delegate { Edit(origin, false); }; updateBtn.Click += delegate { InstallAppUpdate(); };
            foreach (Control c in new Control[] { close, max, min, autoCheck, undoBtn, saveBtn, updateBtn }) { c.Anchor = tr; header.Controls.Add(c); }
            RoundButton supportBtn = SupportDialog.HeaderButton(this); header.Controls.Add(supportBtn); SupportDialog.Place(supportBtn, updateBtn, -352);
        }

        void BuildLeft()
        {
            craftBtn.Click += delegate { ShowCrafts(!craftPanel.Visible); }; presets.Picked += delegate { PickPreset(presets.Selected as Preset); };
            newBtn.Click += delegate { New(); }; copyBtn.Click += delegate { Duplicate(); }; delBtn.Click += delegate { Delete(); };
            left.Controls.AddRange(new Control[] { craftBtn, presets, newBtn, copyBtn, delBtn });
            craftPanel.Visible = false; craftPanel.Fill = Theme.Card; craftPanel.Edge = Theme.Orange; craftList.BackColor = Theme.Card; Field(craftSearchPanel, craftSearch, "Search aircraft...", 9.5f); craftPanel.Controls.AddRange(new Control[] { craftSearchPanel, craftList }); craftList.Empty = "No aircraft with this name.";
            craftSearch.TextChanged += delegate { FillCrafts(); }; craftList.Picked += delegate { if (!craftList.ByKey) TakeCraft(); }; craftList.Opened += delegate { TakeCraft(); };
            craftSearch.KeyDown += delegate(object s, KeyEventArgs e)
            {
                if (e.KeyCode == Keys.Escape) { ShowCrafts(false); e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Down) { craftList.Focus(); craftList.Step(1); e.SuppressKeyPress = true; }
                else if (e.KeyCode == Keys.Enter) { if (craftList.First != null) { craftList.Select(craftList.First, false); TakeCraft(); } e.SuppressKeyPress = true; }
            };
        }

        void BuildMiddle()
        {
            Caption(nameLabel, "NAME OF THE PRESET"); Caption(missionLabel, "OFFERED IN THE MISSION EDITOR FOR"); Field(namePanel, name, "Name", 11f); name.MaxLength = 80;
            name.TextChanged += delegate { if (filling || work == null) return; string was = work.Title; work.Title = name.Text; if (origin != null && work.Title == origin.Title) work.Name = origin.Name; else work.Name = name.Text.Trim(); if (was != work.Title) Changed_(false); };
            chips.Changed += delegate { work.Tasks = new List<int>(chips.Tasks); Changed_(false); }; view.Picked += delegate(int n) { PickStation(n); };
            sumLabel.AutoSize = false; sumLabel.UseMnemonic = false; sumLabel.BackColor = Theme.Panel; sumLabel.ForeColor = Theme.Dim; sumLabel.TextAlign = ContentAlignment.MiddleLeft; sumLabel.AutoEllipsis = true;
            middle.Controls.AddRange(new Control[] { nameLabel, namePanel, missionLabel, chips, view, sumLabel });
        }

        void BuildRight()
        {
            stationLabel.AutoSize = false; stationLabel.UseMnemonic = false; stationLabel.AutoEllipsis = true; stationLabel.BackColor = Theme.Panel; stationLabel.ForeColor = Theme.Orange; stationLabel.Font = new Font("Segoe UI Semibold", 11.5f);
            Field(searchPanel, search, "Search weapon, e.g. laser, tank, GBU...", 9.5f); search.TextChanged += delegate { FillWeapons(); };
            search.KeyDown += delegate(object s, KeyEventArgs e) { if (e.KeyCode == Keys.Escape) { search.Text = ""; e.SuppressKeyPress = true; } else if (e.KeyCode == Keys.Down) { weapons.Focus(); weapons.Step(1); e.SuppressKeyPress = true; } };
            listBox.Padding = new Padding(3, 6, 3, 6); listBox.Fill = Theme.Back; weapons.BackColor = Theme.Back; weapons.Dock = DockStyle.Fill; listBox.Controls.Add(weapons); weapons.Picked += delegate { choice = weapons.Selected as Weapon; ShowInfo(); }; weapons.Opened += delegate { choice = weapons.Selected as Weapon; Mount_(false); };
            infoBox.Fill = Theme.Card; info.BackColor = Theme.Card; info.Dock = DockStyle.Fill; infoBox.Padding = new Padding(4, 5, 4, 5); infoBox.Controls.Add(info);
            risk.BackColor = Theme.Panel; risk.Changed += delegate { Risk(risk); }; yolo.BackColor = Theme.Panel; yolo.Changed += delegate { Risk(yolo); }; riskLabel.AutoSize = false; riskLabel.UseMnemonic = false; riskLabel.BackColor = Theme.Panel; riskLabel.Font = new Font("Segoe UI", 8f);
            mountBtn.Click += delegate { Mount_(false); }; bothBtn.Click += delegate { Mount_(true); }; clearBtn.Click += delegate { Clear(); };
            right.Controls.AddRange(new Control[] { stationLabel, searchPanel, listBox, infoBox, risk, yolo, riskLabel, mountBtn, bothBtn, clearBtn }); RiskText();
        }

        void BuildFoot()
        {
            status.AutoSize = false; status.UseMnemonic = false; status.AutoEllipsis = true; status.BackColor = Theme.Panel; status.ForeColor = Theme.Dim; status.TextAlign = ContentAlignment.MiddleLeft; status.Font = new Font("Segoe UI", 8.5f); foot.Radius = 12; foot.Padding = new Padding(4);
            foreach (RoundButton b in new RoundButton[] { dataBtn, backupBtn, folderBtn }) b.Font = new Font("Segoe UI", 8.5f); foot.Controls.AddRange(new Control[] { status, dataBtn, backupBtn, folderBtn });
            backupBtn.Click += delegate { try { Directory.CreateDirectory(store.BackupFolder); Process.Start(store.BackupFolder); } catch (Exception e) { Say("The backup folder could not be opened: " + e.Message, true); } }; folderBtn.Click += delegate { Folders(); }; dataBtn.Click += delegate { InstallHook(); };
        }

        void Arrange()
        {
            if (!IsHandleCreated && ClientSize.Width < 10) return; int w = ClientSize.Width, h = ClientSize.Height, b = h - Gap - Foot - 8, pw = Math.Max(20, w - 4 * Gap - LeftW - RightW);
            left.Bounds = new Rectangle(Gap, Top_, LeftW, b - Top_); middle.Bounds = new Rectangle(2 * Gap + LeftW, Top_, pw, b - Top_); right.Bounds = new Rectangle(w - Gap - RightW, Top_, RightW, b - Top_); foot.Bounds = new Rectangle(Gap, h - Gap - Foot, w - 2 * Gap, Foot);
            int lh = left.Height, third = (LeftW - 20 - 12) / 3; craftBtn.Bounds = new Rectangle(10, 10, LeftW - 20, 48); presets.Bounds = new Rectangle(4, 66, LeftW - 8, lh - 66 - 50); newBtn.Bounds = new Rectangle(10, lh - 42, third - 8, 32); copyBtn.Bounds = new Rectangle(8 + third, lh - 42, third + 12, 32); delBtn.Bounds = new Rectangle(26 + 2 * third, lh - 42, LeftW - 36 - 2 * third, 32);
            craftPanel.Bounds = new Rectangle(Gap + 6, Top_ + 62, LeftW + 40, Math.Min(620, h - Top_ - 100)); craftSearchPanel.Bounds = new Rectangle(10, 10, craftPanel.Width - 20, 30); craftList.Bounds = new Rectangle(6, 46, craftPanel.Width - 12, craftPanel.Height - 54);
            int mw = middle.Width - 28; nameLabel.Bounds = new Rectangle(14, 10, mw, 15); namePanel.Bounds = new Rectangle(14, 27, Math.Min(mw, 520), 34); missionLabel.Bounds = new Rectangle(14, 70, mw, 15); chips.Bounds = new Rectangle(14, 88, mw, 30); chips.Height = chips.NeededHeight; int y = chips.Bottom + 8;
            sumLabel.Bounds = new Rectangle(14, middle.Height - 34, mw, 26); view.Bounds = new Rectangle(10, y, middle.Width - 20, Math.Max(80, middle.Height - 38 - y));
            int rh = right.Height, rw = RightW - 24, ih = Math.Max(150, Math.Min(270, rh * 36 / 100)), yb = rh - 44; stationLabel.Bounds = new Rectangle(12, 10, rw, 22); searchPanel.Bounds = new Rectangle(12, 38, rw, 30);
            mountBtn.Bounds = new Rectangle(12, yb, 130, 34); bothBtn.Bounds = new Rectangle(150, yb, 118, 34); clearBtn.Bounds = new Rectangle(276, yb, RightW - 288, 34); riskLabel.Bounds = new Rectangle(14, yb - 52, rw - 4, 48); yolo.Location = new Point(12, yb - 74); risk.Location = new Point(12, yb - 96);
            infoBox.Bounds = new Rectangle(12, yb - 104 - ih, rw, ih); listBox.Bounds = new Rectangle(12, 76, rw, infoBox.Top - 8 - 76);
            int fx = foot.Width - 8; foreach (RoundButton q in new RoundButton[] { folderBtn, backupBtn, dataBtn }) { int qw = TextRenderer.MeasureText(q.Text, q.Font).Width + 26; fx -= qw; q.Bounds = new Rectangle(fx, 6, qw, 28); fx -= 6; } status.Bounds = new Rectangle(12, 6, Math.Max(10, fx - 16), 28);
            header.SubRight = header.Width - (updateBtn.Visible ? 530 : 370); header.Invalidate();
        }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); if (store != null) Arrange(); }
        void ToggleMax() { WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized; }

        void RestoreWindow()
        {
            string[] f = settings.Get("Window", "").Split(','); int x, y, w, h; if (f.Length < 4 || !int.TryParse(f[0], out x) || !int.TryParse(f[1], out y) || !int.TryParse(f[2], out w) || !int.TryParse(f[3], out h)) return;
            Rectangle r = new Rectangle(x, y, w, h); bool seen = false; foreach (Screen s in Screen.AllScreens) if (s.WorkingArea.Contains(new Point(x + w / 2, y + 20))) seen = true; if (!seen || w < 600 || h < 400) return;
            StartPosition = FormStartPosition.Manual; Bounds = r; if (f.Length > 4) WindowState = FormWindowState.Maximized;
        }

        // ---- reading everything

        string ExportFile { get { return saved.Length == 0 ? "" : Path.Combine(saved, "LoadoutManager", "dcs_export.tsv"); } }

        void LoadAll(string type, string preset)
        {
            catalog = Catalog.Load(ExportFile.Length > 0 ? ExportFile : null); store = new PresetStore(dcs, saved, Path.Combine(baseDir, "backup", "UnitPayloads")); if (pictures != null) pictures.Dispose(); pictures = new Pictures(dcs, saved);
            foreach (string t in store.Types) if (!catalog.Aircraft.ContainsKey(t)) catalog.FromPresets(t, store.For(t));
            view.Catalog = catalog; view.Pictures = pictures; Aircraft a; if (!catalog.Aircraft.TryGetValue(type, out a)) a = catalog.Aircraft["A-10C_2"]; choice = null; OpenAircraft(a, preset);
        }

        void DefaultStatus()
        {
            if (store.Problems.Count > 0) { Say(string.Join("  ", store.Problems.ToArray()), true); return; }
            if (dcs.Length == 0 || saved.Length == 0) { Say((dcs.Length == 0 ? "DCS World was not found: no pictures and built-in presets. " : "The Saved Games folder of DCS was not found. ") + "Choose it with \"Folders\".", true); return; }
            if (store.Unreadable.Contains(aircraft.Id)) { Say("The presets DCS brings for this aircraft are written as a program and cannot be shown here. Your own ones work as usual.", false); return; }
            string v = InstalledVersion(), s = catalog.ExportVersion.Length == 0 ? "Stations and weapons: built-in list" : "Stations and weapons: read from DCS " + catalog.ExportVersion;
            if (catalog.ExportVersion.Length > 1 && v.Length > 0 && v != catalog.ExportVersion) s += " (DCS is now " + v + ", read the data again)"; if (HookWaiting) s = "The data will be read at the next start of DCS. Press F5 here afterwards."; string err = Path.Combine(saved, "LoadoutManager", "export_error.txt"); if (!HookWaiting && catalog.ExportVersion.Length == 0 && File.Exists(err)) s = "Reading the data from DCS failed, the built-in list is used.";
            Say(DcsRuns() ? "DCS is running. Presets you save appear after a restart of DCS." : s, DcsRuns());
        }
        void Say(string s, bool warn) { status.Text = s; status.ForeColor = warn ? Theme.OrangeHot : Theme.Dim; }
        static bool DcsRuns() { try { foreach (string n in new string[] { "DCS", "DCS_server" }) { Process[] p = Process.GetProcessesByName(n); foreach (Process q in p) q.Dispose(); if (p.Length > 0) return true; } } catch { } return false; }
        string InstalledVersion() { try { System.Text.RegularExpressions.Match m = System.Text.RegularExpressions.Regex.Match(File.ReadAllText(Path.Combine(dcs, "autoupdate.cfg")), "\"version\"\\s*:\\s*\"([^\"]+)\""); return m.Groups[1].Value; } catch { return ""; } }

        // ---- aircraft

        void ShowCrafts(bool on) { craftPanel.Visible = on; craftBtn.Open = on; craftBtn.Invalidate(); if (on) { craftSearch.Text = ""; FillCrafts(); craftPanel.BringToFront(); craftSearch.Focus(); } }
        // A click anywhere else closes the list of aircraft.
        public bool PreFilterMessage(ref Message m)
        {
            if ((m.Msg == 0x201 || m.Msg == 0xA1) && craftPanel.Visible) { Point p = Cursor.Position; if (!craftPanel.RectangleToScreen(craftPanel.ClientRectangle).Contains(p) && !craftBtn.RectangleToScreen(craftBtn.ClientRectangle).Contains(p)) ShowCrafts(false); } return false;
        }
        void FillCrafts()
        {
            string q = craftSearch.Text.Trim(); List<Aircraft> all = new List<Aircraft>(catalog.Aircraft.Values); all.Sort(delegate(Aircraft a, Aircraft b) { return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase); }); List<ListItem> l = new List<ListItem>();
            for (int g = 0; g < 3; g++)
            {
                ListItem head = new ListItem(); head.Header = new string[] { "WITH PRESETS OF YOUR OWN", "FLYABLE", "AI ONLY" }[g]; int at = l.Count;
                foreach (Aircraft a in all)
                {
                    if (a.Stations.Count == 0) continue; int n = store.OwnCount(a.Id); if ((n > 0 ? 0 : a.Flyable ? 1 : 2) != g || (q.Length > 0 && a.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0 && a.Id.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    ListItem i = new ListItem(); i.Title = a.Name; i.Value = a; i.Sub = a.Id + "  ·  " + a.Stations.Count + (a.Stations.Count == 1 ? " station" : " stations"); if (n > 0) i.Tag = n + " OWN"; l.Add(i); head.Children++;
                }
                if (head.Children > 0) l.Insert(at, head);
            }
            craftList.SetItems(l); craftList.Select(aircraft, true);
        }
        void TakeCraft() { Aircraft a = craftList.Selected as Aircraft; ShowCrafts(false); if (a == null || a == aircraft || !MayLeave()) return; OpenAircraft(a, ""); }

        void OpenAircraft(Aircraft a, string preset)
        {
            aircraft = a; view.Aircraft = a; craftBtn.Text = a.Name; craftBtn.Sub = a.Id + (a.Known ? "" : "  ·  not in the list, weapons as far as presets use them"); craftBtn.Invalidate(); settings.Set("Aircraft", a.Id); station = a.Stations.Count > 0 ? First(a) : -1;
            List<Preset> l = store.For(a.Id); Preset p = l.Find(delegate(Preset q) { return q.Name == preset; }) ?? (l.Count > 0 ? l[0] : null); origin = null; work = null; FillPresets(); if (p != null) Edit(p, true); else StartNew(); DefaultStatus();
        }
        static int First(Aircraft a) { int n = int.MaxValue; foreach (Station s in a.Stations) n = Math.Min(n, s.Number); return n; }

        // ---- presets

        bool Dirty { get { return work != null && (origin == null ? work.Mounts.Count > 0 || work.Title != "New preset" : !work.Same(origin)); } }

        // Asks before changes are lost. false = stay here.
        bool MayLeave()
        {
            if (!Dirty) return true;
            int a = ask("Save the changes?", "\"" + work.Title + "\" for the " + aircraft.Name + " has changes that are not saved.", new string[] { "Save", "Discard", "Cancel" }); return a == 1 || (a == 0 && Save());
        }

        string Summary(Preset p)
        {
            Dictionary<string, int> n = new Dictionary<string, int>(); List<string> order = new List<string>(); foreach (Mount m in p.Mounts.Values) { string s = catalog.Find(m.Clsid).Name; int i = s.IndexOf(" - ", StringComparison.Ordinal); if (i > 3 && !s.StartsWith("LAU") && !s.StartsWith("BRU") && !s.StartsWith("TER") && !s.StartsWith("M2")) s = s.Substring(0, i); if (!n.ContainsKey(s)) { n[s] = 0; order.Add(s); } n[s]++; }
            StringBuilder b = new StringBuilder(); foreach (string s in order) { if (b.Length > 0) b.Append(", "); if (n[s] > 1) b.Append(n[s]).Append(" x "); b.Append(s); } return b.Length == 0 ? "no weapons" : b.ToString();
        }

        void FillPresets()
        {
            List<Preset> l = store.For(aircraft.Id); List<ListItem> items = new List<ListItem>(); bool dirty = Dirty;
            for (int g = 0; g < 2; g++)
            {
                ListItem head = new ListItem(); head.Header = g == 0 ? "YOUR PRESETS" : "PRESETS OF DCS"; int at = items.Count;
                if (g == 0 && origin == null && work != null) { ListItem i = new ListItem(); i.Title = work.Title; i.Sub = Summary(work); i.Value = work; i.Tag = dirty ? "NOT SAVED" : "NEW"; items.Add(i); head.Children++; }
                foreach (Preset p in l)
                {
                    if (p.Own != (g == 0)) continue; Preset s = p == origin ? work : p; ListItem i = new ListItem(); i.Title = s.Title.Length == 0 ? "(no name)" : s.Title; i.Sub = Summary(s); i.Value = p; if (p == origin && dirty) i.Tag = "NOT SAVED"; else if (p.BuiltIn != null) i.Tag = "CHANGED"; items.Add(i); head.Children++;
                }
                if (head.Children > 0) items.Insert(at, head);
            }
            presets.Refill(items); presets.Select(origin ?? work, false);
        }

        void PickPreset(Preset p)
        {
            if (p == null || p == origin || p == work) return; string n = p.Name; bool own = p.Own; if (!MayLeave()) { presets.Select(origin ?? work, false); return; }
            p = store.For(aircraft.Id).Find(delegate(Preset q) { return q.Name == n; }); if (p != null) Edit(p, false);
        }

        void Edit(Preset p, bool scroll) { if (p == null) { StartNew(); return; } origin = p; work = p.Copy(); settings.Set("Preset", p.Name); ShowWork(); presets.Select(p, scroll); }
        void StartNew() { origin = null; work = new Preset(); work.Name = work.Title = "New preset"; work.Own = true; work.Tasks.Add(-1); ShowWork(); }

        void New() { if (!MayLeave()) return; StartNew(); work.Title = work.Name = FreeName("New preset"); ShowWork(); name.Focus(); name.SelectAll(); }
        void Duplicate()
        {
            if (work == null || !MayLeave()) return; Preset from = origin ?? work; if (origin != null) { string n = from.Name; from = store.For(aircraft.Id).Find(delegate(Preset q) { return q.Name == n; }) ?? from; }
            Preset p = from.Copy(); p.Source = null; p.BuiltIn = null; p.Own = true; p.Title = p.Name = FreeName(from.Title.Replace("\"", "").Replace("'", "") + " copy"); origin = null; work = p; ShowWork(); name.Focus(); name.SelectAll();
        }
        string FreeName(string s) { List<Preset> l = store.For(aircraft.Id); string n = s; for (int i = 2; l.Exists(delegate(Preset p) { return p.Name == n; }); i++) n = s + " " + i; return n; }

        void Delete()
        {
            if (origin == null) { if (!Dirty || ask("Discard the new preset?", "\"" + work.Title + "\" is not saved yet.", new string[] { "Discard", "Cancel" }) == 0) { List<Preset> l = store.For(aircraft.Id); if (l.Count > 0) Edit(l[0], true); else StartNew(); } return; }
            if (!origin.Own) return; Preset p = origin; bool reset = p.BuiltIn != null;
            if (ask(reset ? "Back to the preset of DCS?" : "Delete this preset?", (reset ? "Your version of \"" + p.Title + "\" is removed, the original of DCS is used again." : "\"" + p.Title + "\" for the " + aircraft.Name + " is deleted.") + "\nThe file is copied to the backup folder first.", new string[] { reset ? "Reset" : "Delete", "Cancel" }) != 0) return;
            try { store.Delete(aircraft.Id, p); } catch (Exception e) { Failed(e); return; }
            List<Preset> rest = store.For(aircraft.Id); Preset next = rest.Find(delegate(Preset q) { return q.Name == p.Name; }) ?? (rest.Count > 0 ? rest[0] : null); origin = null; work = null; Edit(next, true); Done((reset ? "Reset to the preset of DCS: " : "Deleted: ") + p.Title);
        }

        bool Save()
        {
            if (work == null || !Dirty) return true; work.Title = work.Title.Trim(); if (origin == null || work.Title != origin.Title) work.Name = work.Title;
            if (work.Tasks.Count == 0) { Say("Choose at least one mission, otherwise the Mission Editor never offers this preset.", true); ask("One thing is missing", "Choose at least one mission (or \"All missions\"), otherwise the Mission Editor never offers this preset.", new string[] { "OK" }); return false; }
            string t = aircraft.Id;
            try
            {
                if ((origin == null || work.Name != origin.Name) && store.For(t).Exists(delegate(Preset q) { return q != origin && q.Name == work.Name; })) throw new PresetException("There is already a preset with the name \"" + work.Name + "\". Choose another name.");
                Preset p = store.Save(t, origin, work); Edit(store.For(t).Find(delegate(Preset q) { return q.Name == p.Name; }), true); Done("Saved: " + p.Title); return true;
            }
            catch (Exception e) { Failed(e); return false; }
        }
        void Done(string s) { settings.Save(); if (DcsRuns()) Say(s + ". DCS is running: it shows the change after a restart, and saving a loadout inside DCS before that overwrites it.", true); else Say(s + ". DCS shows it in the Mission Editor and when rearming.", false); }
        void Failed(Exception e) { Log.Write("save: " + e); Say(e.Message.Replace("\n", " "), true); ask("Not saved", e is PresetException ? e.Message : "The file could not be written:\n" + e.Message, new string[] { "OK" }); }

        // ---- the preset on screen

        void ShowWork() { filling = true; name.Text = work.Title; filling = false; chips.Set(aircraft, work.Tasks); view.Preset = work; if (aircraft.Station(station) == null) station = aircraft.Stations.Count > 0 ? First(aircraft) : -1; Arrange(); PickStation(station); Changed_(false); }

        void Changed_(bool list)
        {
            FillPresets(); bool d = Dirty; saveBtn.Enabled = d; undoBtn.Enabled = d; delBtn.Enabled = origin == null || origin.Own; delBtn.Text = origin != null && origin.BuiltIn != null ? "Reset" : "Delete"; delBtn.Invalidate();
            Text = (d ? "* " : "") + work.Title + " - " + AppName; header.Sub = aircraft.Name + "  ·  " + work.Title + (d ? "  ·  not saved" : origin != null && !origin.Own ? "  ·  preset of DCS, saving makes your own version of it" : ""); ShowSum(); if (list) FillWeapons(); ShowInfo(); view.Invalidate();
        }

        void ShowSum()
        {
            double kg = 0; int bad = 0; string missing = ""; foreach (KeyValuePair<int, Mount> m in work.Mounts) { kg += catalog.Find(m.Value.Clsid).Kg; Station s = aircraft.Station(m.Key); if (aircraft.Known && (s == null || !s.Allows(m.Value.Clsid))) bad++; if (missing.Length == 0 && s != null && !Unlocked) missing = RuleProblem(s, m.Value.Clsid); }
            sumLabel.Text = "Payload " + (kg > 0 ? InfoPanel.KgText(kg) : "0 kg") + "  ·  " + work.Mounts.Count + " of " + aircraft.Stations.Count + " stations" + (bad > 0 ? "  ·  " + bad + (bad == 1 ? " weapon is" : " weapons are") + " not allowed there (red): the ground crew leaves " + (bad == 1 ? "it" : "them") + " out" : missing.Length > 0 ? "  ·  " + missing : ""); sumLabel.ForeColor = bad > 0 || missing.Length > 0 ? Theme.Bad : Theme.Dim;
        }

        bool Fits(Rule r) { Mount m; if (!work.Mounts.TryGetValue(r.Other, out m)) return r.Clsids.Contains("") || r.Clsids.Contains("<CLEAN>"); return r.Any || r.Clsids.Contains(m.Clsid); }
        string RuleProblem(Station s, string clsid)
        {
            foreach (Rule r in s.Rules) if (r.Weapon.Clsid == clsid && r.Required != Fits(r)) return "Station " + s.Title + (r.Required ? " needs " + (r.Clsids.Count > 0 && r.Clsids[0].Length > 0 ? catalog.Find(r.Clsids[0]).Name : r.Any ? "a weapon" : "nothing") + " on station " : " does not go together with station ") + (aircraft.Station(r.Other) == null ? r.Other.ToString() : aircraft.Station(r.Other).Title); return "";
        }

        // ---- station and weapons

        void PickStation(int n)
        {
            station = n; view.Selected = n; Station s = aircraft.Station(n), o = s == null ? null : aircraft.Opposite(s); Mount m; stationLabel.Text = s == null ? "No station" : "Station " + s.Title + (o == null ? "" : "  (other side: " + o.Title + ")");
            if (work.Mounts.TryGetValue(n, out m)) choice = catalog.Find(m.Clsid); else if (choice != null && s != null && !May(s, choice.Clsid)) choice = null; FillWeapons(); weapons.Select(choice, true); ShowInfo(); view.Invalidate();
        }

        void FillWeapons()
        {
            Station s = aircraft.Station(station); List<ListItem> l = new List<ListItem>(); string[] q = search.Text.Trim().ToLowerInvariant().Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries); Mount m; work.Mounts.TryGetValue(station, out m);
            if (s != null)
            {
                List<Weapon> all = yolo.On ? new List<Weapon>(catalog.Weapons.Values) : risk.On ? OfAircraft() : new List<Weapon>(s.Weapons); if (m != null && !May(s, m.Clsid)) all.Insert(0, catalog.Find(m.Clsid));
                foreach (string cat in Catalog.Categories)
                {
                    ListItem head = new ListItem(); head.Header = cat.ToUpperInvariant(); int at = l.Count; List<ListItem> part = new List<ListItem>();
                    foreach (Weapon w in all)
                    {
                        if (w.Info.Category != cat) continue; bool ok = s.Allows(w.Clsid); if (!Unlocked && s.Obsolete.Contains(w.Clsid) && (m == null || m.Clsid != w.Clsid)) continue;
                        if (q.Length > 0) { string t = (w.Name + " " + w.Info.Category + " " + w.Info.Guidance + " " + w.Info.Best + " " + w.Info.Effect).ToLowerInvariant(); if (!Array.TrueForAll(q, delegate(string k) { return t.Contains(k); })) continue; }
                        ListItem i = new ListItem(); i.Title = w.Name; i.Value = w; string gd = w.Info.Guidance; int cut = gd.IndexOfAny(new char[] { ',', ';', '(' }); if (cut > 0) gd = gd.Substring(0, cut).Trim(); i.Sub = (gd == "-" ? w.Info.Category : gd) + (w.Kg > 0 ? "  ·  " + w.Kg.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " kg" : "");
                        if (!ok && aircraft.Known) { i.Dot = Theme.Bad; i.Sub = "not allowed here  ·  " + i.Sub; } if (m != null && m.Clsid == w.Clsid) i.Tag = "MOUNTED"; part.Add(i); head.Children++;
                    }
                    part.Sort(delegate(ListItem a, ListItem b) { bool x = a.Dot.IsEmpty, y = b.Dot.IsEmpty; return x != y ? (x ? -1 : 1) : string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase); }); if (part.Count > 0) { l.Add(head); l.AddRange(part); }
                }
            }
            weapons.Empty = q.Length > 0 ? "No weapon of this station matches the search." : "No weapon is known for this station."; weapons.Refill(l); weapons.Select(choice, false);
        }

        void ShowInfo()
        {
            Station s = aircraft == null ? null : aircraft.Station(station); string note = ""; bool bad = false; Mount m = null; if (work != null) work.Mounts.TryGetValue(station, out m); Station o = s == null ? null : aircraft.Opposite(s);
            if (choice != null && s != null)
            {
                bool here = m != null && m.Clsid == choice.Clsid; if (aircraft.Known && !s.Allows(choice.Clsid)) { note = (here ? "Mounted, but not" : "Not") + " allowed on station " + s.Title + "."; bad = true; }
                else if (here) note = "Mounted on station " + s.Title + "." + (Preset.HasSettings(m) ? " Its fuze or laser settings stay as saved in DCS." : ""); string r = RuleProblem(s, choice.Clsid); if (!bad && here && r.Length > 0) { note = r + "."; bad = true; }
            }
            info.Show_(choice, note, bad); bool may = choice != null && s != null && May(s, choice.Clsid); mountBtn.Enabled = may && (m == null || m.Clsid != choice.Clsid); Weapon w2 = may && o != null ? catalog.Mirror(choice, o, May(o, choice.Clsid)) : null; bothBtn.Enabled = w2 != null; clearBtn.Enabled = m != null;
        }

        // Mounts the chosen weapon; both = also on the opposite station. What the weapon needs on other stations comes along, what it rules out goes.
        void Mount_(bool both)
        {
            Station s = aircraft.Station(station); if (s == null || choice == null || !May(s, choice.Clsid)) return; List<string> notes = new List<string>(); Put(s, choice, null, notes, 0);
            if (both) { Station o = aircraft.Opposite(s); Weapon w = o == null ? null : catalog.Mirror(choice, o, May(o, choice.Clsid)); if (w != null) Put(o, w, work.Mounts[s.Number].Clsid == w.Clsid ? work.Mounts[s.Number].Raw : null, notes, 0); }
            Changed_(true); if (notes.Count > 0) Say(string.Join(" ", notes.ToArray()), true); else DefaultStatus();
        }
        void Put(Station s, Weapon w, LuaTable raw, List<string> notes, int depth)
        {
            Mount old; if (work.Mounts.TryGetValue(s.Number, out old) && old.Clsid == w.Clsid && raw == null) raw = old.Raw;        // the same weapon keeps its settings
            work.Mounts[s.Number] = new Mount(w.Clsid, raw); if (Unlocked || depth > 3) return;
            foreach (Rule r in s.Rules)
            {
                if (r.Weapon.Clsid != w.Clsid || r.Required == Fits(r)) continue; Station o = aircraft.Station(r.Other); if (o == null) continue;
                string first = r.Clsids.Find(delegate(string c) { return c.Length > 0 && o.Allows(c); }); 
                if (r.Required && !r.Clsids.Contains("") && first != null) { Put(o, catalog.Find(first), null, notes, depth + 1); notes.Add("Station " + o.Title + " now has " + catalog.Find(first).Name + ", station " + s.Title + " needs it."); }
                else if (!r.Required || r.Clsids.Contains("")) { work.Mounts.Remove(o.Number); notes.Add("Station " + o.Title + " was emptied, it does not go together with " + w.Name + "."); }
            }
        }
        void Clear() { if (work == null || !work.Mounts.Remove(station)) return; Changed_(true); }

        // The two switches: all weapons of this aircraft on all of its stations, or everything in the game (YOLO). One at a time, the second includes the first.
        bool Unlocked { get { return risk.On || yolo.On; } }
        bool May(Station s, string clsid) { return yolo.On || s.Allows(clsid) || (risk.On && aircraft.Stations.Exists(delegate(Station q) { return q.Allows(clsid); })); }
        List<Weapon> OfAircraft() { List<Weapon> l = new List<Weapon>(); HashSet<string> seen = new HashSet<string>(); foreach (Station s in aircraft.Stations) foreach (Weapon w in s.Weapons) if (seen.Add(w.Clsid)) l.Add(w); return l; }

        void Risk(MiniToggle t)
        {
            const string Warning = "\n\nSuch a loadout may look wrong, not fire, fall through the aircraft or crash the mission. The Mission Editor accepts it, but the ground crew leaves out weapons that are not allowed on a station, and servers can refuse it.";
            if (t.On)
            {
                MiniToggle other = t == risk ? yolo : risk; bool less = t == risk && yolo.On;                 // from YOLO back to the weapons of the aircraft needs no question
                if (!less && ask(t == yolo ? "YOLO mode, at your own risk" : "At your own risk", (t == yolo ? "Every weapon in the game can now be put on every station, also weapons this aircraft has never carried." : "All weapons that fit anywhere on this aircraft can now be put on every one of its stations.") + Warning, new string[] { t == yolo ? "YOLO" : "Allow them", "Cancel" }) != 0) t.On = false; else other.On = false;
            }
            RiskText(); if (choice != null) { Station s = aircraft.Station(station); if (s != null && !May(s, choice.Clsid)) choice = null; } FillWeapons(); weapons.Select(choice, true); ShowInfo(); ShowSum();
        }
        void RiskText() { riskLabel.Text = Unlocked ? (yolo.On ? "YOLO, AT YOUR OWN RISK." : "AT YOUR OWN RISK.") + " Weapons may not work or look wrong. Works through the Mission Editor only, the ground crew leaves such weapons out." : "Both off: only weapons that DCS allows on this station.\nOn: at your own risk."; riskLabel.ForeColor = Unlocked ? Theme.Bad : Theme.Dim; }

        // ---- folders and data from DCS

        void Folders()
        {
            int a = ask("Folders", "DCS World:\n" + (dcs.Length == 0 ? "not found" : dcs) + "\n\nSaved Games folder of DCS (your presets):\n" + (saved.Length == 0 ? "not found" : saved), new string[] { "Close", "Saved Games...", "DCS World..." }); if (a < 1 || !MayLeave()) return;
            using (FolderBrowserDialog d = new FolderBrowserDialog())
            {
                d.Description = a == 2 ? "Folder of DCS World (with MissionEditor and CoreMods in it)" : "Saved Games folder of DCS (usually Saved Games\\DCS)"; d.SelectedPath = a == 2 ? dcs : saved; if (d.ShowDialog(this) != DialogResult.OK) return;
                if (a == 2) { if (!DcsLocator.IsDcs(d.SelectedPath)) { ask("Not a DCS folder", "There is no MissionEditor folder in\n" + d.SelectedPath, new string[] { "OK" }); return; } dcs = d.SelectedPath; settings.Set("DcsPath", dcs); }
                else { if (!Directory.Exists(Path.Combine(d.SelectedPath, "Config")) && !Directory.Exists(Path.Combine(d.SelectedPath, "MissionEditor"))) { ask("Not a DCS folder", "This does not look like the Saved Games folder of DCS (no Config folder):\n" + d.SelectedPath, new string[] { "OK" }); return; } saved = d.SelectedPath; settings.Set("SavedGames", saved); }
            }
            settings.Save(); LoadAll(aircraft.Id, "");
        }
        void Reload() { if (!MayLeave()) return; LoadAll(aircraft.Id, origin != null ? origin.Name : ""); }

        string HookFile { get { return Path.Combine(saved, "Scripts", "Hooks", HookName); } }
        bool HookWaiting { get { return saved.Length > 0 && File.Exists(HookFile); } }
        void InstallHook()
        {
            if (saved.Length == 0) { DefaultStatus(); return; }
            if (HookWaiting) { if (ask("Read data from DCS", "The small script is already in place and runs at the next start of DCS.", new string[] { "OK", "Remove it" }) == 1) { try { File.Delete(HookFile); } catch { } DefaultStatus(); } return; }
            if (ask("Read data from DCS", "The built-in list covers the aircraft and weapons of DCS 2.9. DCS itself can write the exact list for your installation, with mods and with the rules between stations.\n\nFor this the app puts a small script into Saved Games\\DCS\\Scripts\\Hooks. It runs once at the next start of DCS, only reads, and deletes itself.", new string[] { "Put it there", "Cancel" }) != 0) return;
            try { Directory.CreateDirectory(Path.GetDirectoryName(HookFile)); using (Stream s = typeof(MainForm).Assembly.GetManifestResourceStream("export_hook.lua")) using (StreamReader r = new StreamReader(s)) File.WriteAllText(HookFile, r.ReadToEnd().Replace("\r\n", "\n"), new UTF8Encoding(false)); DefaultStatus(); }
            catch (Exception e) { Failed(e); }
        }

        // ---- keys, closing, updates

        protected override bool ProcessCmdKey(ref Message m, Keys k)
        {
            if (k == (Keys.Control | Keys.S)) { Save(); return true; } if (k == (Keys.Control | Keys.N)) { New(); return true; } if (k == (Keys.Control | Keys.D)) { Duplicate(); return true; } if (k == Keys.F5) { Reload(); return true; }
            if (k == Keys.Escape && craftPanel.Visible) { ShowCrafts(false); return true; } if (k == Keys.Delete && !(ActiveControl is TextBox) && !name.Focused && !search.Focused && !craftSearch.Focused) { Clear(); return true; } return base.ProcessCmdKey(ref m, k);
        }
        protected override void OnActivated(EventArgs e) { base.OnActivated(e); if (store != null && (HookWaiting || status.Text.StartsWith("The data will be read"))) DefaultStatus(); }
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e); if (!MayLeave()) { e.Cancel = true; return; } stopped = true; Application.RemoveMessageFilter(this); Rectangle r = WindowState == FormWindowState.Normal ? Bounds : RestoreBounds;
            settings.Set("Window", r.X + "," + r.Y + "," + r.Width + "," + r.Height + (WindowState == FormWindowState.Maximized ? ",max" : "")); settings.Save();
        }

        static void Background(Action w) { ThreadPool.QueueUserWorkItem(delegate { w(); }); }
        void Ui(Action a) { try { if (!stopped && !IsDisposed && IsHandleCreated) BeginInvoke(a); } catch { } }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e); Arrange(); Application.AddMessageFilter(this); if (!autoCheck.On) return; string url = settings.Get("UpdateManifestUrl", AppInfo.ManifestUrl);
            Background(delegate
            {
                try
                {
                    Manifest m = Manifest.Parse(Http.GetString(url)); Log.Write("manifest: latest " + m.Version + ", running " + AppInfo.Version);
                    if (Manifest.IsNewer(m.Version, AppInfo.Version) && !string.IsNullOrEmpty(m.ExeUrl)) Ui(delegate { appUpdate = m; updateBtn.Text = "Update to v" + m.Version; updateBtn.Visible = true; Arrange(); });
                }
                catch (Exception x) { Log.Write("app update check failed: " + x.Message); }
            });
        }
        void InstallAppUpdate()
        {
            Manifest m = appUpdate; if (m == null || !MayLeave()) return; if (origin != null) Edit(origin, false); else StartNew(); updateBtn.Enabled = false; updateBtn.Text = "Downloading..."; string exe = Application.ExecutablePath;
            Background(delegate
            {
                try { SelfUpdate.Install(m, exe); Log.Write("updated to " + m.Version); Ui(delegate { Process.Start(exe); Close(); }); }
                catch (Exception x)
                {
                    Log.Write("app update failed: " + x.Message);
                    Ui(delegate { updateBtn.Enabled = true; updateBtn.Text = "Update to v" + m.Version; if (ask("Update failed", "The update could not be installed:\n" + x.Message, new string[] { "Open download page", "Close" }) == 0) try { Process.Start("https://github.com/" + AppInfo.Repo + "/releases/latest"); } catch { } });
                }
            });
        }

        [STAThread]
        static void Main() { Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false); Application.Run(new MainForm()); }
    }
}
