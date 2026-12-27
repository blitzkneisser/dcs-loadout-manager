// UI test: opens the real main window on a copy of the presets, edits, saves and deletes, and stores screenshots in tests\work_ui.
// UiTest.exe <DCS World folder> [Saved Games\DCS to copy presets from]
// UiTest.exe shot <aircraft> <preset> <station> <file.png> [DCS World folder]: picture for the README; without the folder there is no picture of DCS in it.
// Private members of MainForm are reached by reflection: after renaming one, adjust the names used here.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using LoadoutManager;

static class UiTest
{
    const BindingFlags Hidden = BindingFlags.NonPublic | BindingFlags.Instance; static readonly string dir = AppDomain.CurrentDomain.BaseDirectory, saved = Path.Combine(dir, "saved"); static MainForm form; static int fails, answer; static List<string> asked = new List<string>();
    static void Check(string what, bool ok) { Console.WriteLine((ok ? "PASS  " : "FAIL  ") + what); if (!ok) fails++; }
    static T Get<T>(string name) { return (T)typeof(MainForm).GetField(name, Hidden).GetValue(form); }
    static object Call(string method, params object[] args) { return typeof(MainForm).GetMethod(method, Hidden).Invoke(form, args); }
    static void Pump(int ms) { DateTime end = DateTime.Now.AddMilliseconds(ms); while (DateTime.Now < end) { Application.DoEvents(); Thread.Sleep(5); } }
    static void Shot(string name) { Pump(120); using (Bitmap b = new Bitmap(form.Width, form.Height)) { form.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, name + ".png")); } }
    static void Open(string type) { Call("OpenAircraft", Get<Catalog>("catalog").Aircraft[type], ""); Pump(30); }
    static Preset Find(string name) { return Get<PresetStore>("store").For(Get<Aircraft>("aircraft").Id).Find(delegate(Preset p) { return p.Name == name; }); }
    static void Choose(string contains) { foreach (Weapon w in Get<Catalog>("catalog").Weapons.Values) if (w.Name.Contains(contains) && (bool)Call("May", Get<Aircraft>("aircraft").Station(Get<int>("station")), w.Clsid)) { typeof(MainForm).GetField("choice", Hidden).SetValue(form, w); Get<ItemList>("weapons").Select(w, true); Call("ShowInfo"); return; } Check("weapon " + contains + " is offered", false); }
    static bool Dirty { get { return (bool)typeof(MainForm).GetProperty("Dirty", Hidden).GetValue(form, null); } }

    // The Support button opens the window; its two buttons lead to the right pages (no browser is started here); Esc closes it.
    static void Support()
    {
        List<string> opened = new List<string>(); SupportDialog.Open = delegate(string u) { opened.Add(u); }; bool shown = false, readable = true; MethodInfo click = typeof(Control).GetMethod("OnClick", Hidden);
        RoundButton button = null; foreach (Control c in Get<Control>("header").Controls) if (c.Text.EndsWith(" Support")) button = (RoundButton)c;
        Check("support button is in the header", button != null && button.Visible); if (button == null) return;
        foreach (Control c in button.Parent.Controls) if (c != button && c.Visible && c.Bounds.IntersectsWith(button.Bounds)) Check("support button covers " + c.Text, false);
        System.Windows.Forms.Timer t = new System.Windows.Forms.Timer(); t.Interval = 400;
        t.Tick += delegate
        {
            t.Stop(); SupportDialog d = null; foreach (Form f in Application.OpenForms) if (f is SupportDialog) d = (SupportDialog)f; if (d == null) return; shown = true;
            foreach (Control c in new List<Control>(Cast(d.Controls))) { if (c is RoundButton) click.Invoke(c, new object[] { EventArgs.Empty }); if (c is Label && TextRenderer.MeasureText(c.Text, c.Font, new Size(c.Width, 0), TextFormatFlags.WordBreak).Height > c.Height) readable = false; }
            using (Bitmap b = new Bitmap(d.Width, d.Height)) { d.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, "support.png")); }
            typeof(SupportDialog).GetMethod("OnKeyDown", Hidden).Invoke(d, new object[] { new KeyEventArgs(Keys.Escape) });
        };
        t.Start(); click.Invoke(button, new object[] { EventArgs.Empty });
        Check("support window: both links, whole text visible", shown && readable && string.Join(" ", opened.ToArray()) == "https://ko-fi.com/blitzkneisser https://buymeacoffee.com/blitzkneisser");
        Control update = Get<Control>("updateBtn"); int x = button.Left; Size full = form.Size; form.Size = form.MinimumSize; update.Visible = true; Pump(100); Shot("support_update"); Check("update button pushes the support button aside", button.Right <= update.Left && button.Left > 0);
        update.Visible = false; form.Size = full; Pump(100); Check("and back", button.Left == x);
    }
    static List<Control> Cast(Control.ControlCollection l) { List<Control> r = new List<Control>(); foreach (Control c in l) r.Add(c); return r; }

    [STAThread]
    static int Main(string[] a)
    {
        if (a.Length == 0) a = new string[] { "" }; bool shot = a[0] == "shot"; string dcs = shot ? (a.Length > 5 ? a[5] : "") : a[0]; if (Directory.Exists(saved)) Directory.Delete(saved, true); string pre = PresetStore.FolderIn(saved); Directory.CreateDirectory(pre);
        if (!shot && a.Length > 1) foreach (string f in Directory.GetFiles(PresetStore.FolderIn(a[1]))) File.Copy(f, Path.Combine(pre, Path.GetFileName(f)));
        File.WriteAllText(Path.Combine(dir, "settings.ini"), "CheckForUpdates=false\r\nDcsPath=" + dcs + "\r\nSavedGames=" + saved + "\r\n");
        Application.ThreadException += delegate(object s, ThreadExceptionEventArgs e) { Check("no exception in the window: " + e.Exception, false); };
        Application.EnableVisualStyles(); form = new MainForm(); PresetStore st = Get<PresetStore>("store"); if (!st.Folder.StartsWith(dir, StringComparison.OrdinalIgnoreCase) || !st.BackupFolder.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) { Console.WriteLine("STOP: not working on the copy: " + st.Folder); return 2; }
        Func<string, string, string[], int> real = Get<Func<string, string, string[], int>>("ask"), fake = delegate(string t, string s, string[] b) { asked.Add(t); return answer; }; typeof(MainForm).GetField("ask", Hidden).SetValue(form, fake); form.Show();
        if (shot) { typeof(MainForm).GetField("dcs", Hidden).SetValue(form, dcs); Call("LoadAll", a[1], a[2]);
            if (dcs.Length == 0) { Call("New"); Get<TextBox>("name").Text = a[2]; MissionChips ch = Get<MissionChips>("chips"); Get<Preset>("work").Tasks = new List<int> { 31, 32 }; ch.Set(Get<Aircraft>("aircraft"), Get<Preset>("work").Tasks); foreach (string m in new string[] { "11 LAU-105", "10 LITENING", "1 ALQ-184", "3 LAU-88 - 2 x AGM-65D|LAU-117 - AGM-65D", "4 GBU-12 -", "5 Mk-82 -" }) { int sp = m.IndexOf(' '); Call("PickStation", int.Parse(m.Substring(0, sp))); foreach (string part in m.Substring(sp + 1).Split('|')) { bool there = false; foreach (Weapon q in Get<Aircraft>("aircraft").Station(Get<int>("station")).Weapons) if (q.Name.Contains(part)) there = true; if (there) { Choose(part); Call("Mount_", int.Parse(m.Substring(0, sp)) < 6 && m[0] != '1'); break; } } } Call("Save"); }
            Call("PickStation", int.Parse(a[3])); Call("Say", "", false); Shot("readme"); File.Copy(Path.Combine(dir, "readme.png"), a[4], true); form.Close(); return 0; }
        Shot("1_start"); Support(); int start = st.OwnCount("A-10C_2");

        Open("A-10C_2"); Call("PickStation", 3); Choose("GBU-12"); Call("Mount_", true); Preset w = Get<Preset>("work"); Check("both sides mounted", w.Mounts.ContainsKey(3) && w.Mounts.ContainsKey(9) && w.Mounts[3].Clsid == w.Mounts[9].Clsid); Check("changes are noticed", Dirty); Shot("2_changed");
        Preset before = Get<Preset>("origin"); Preset other = st.For("A-10C_2").Find(delegate(Preset p) { return p != before; });
        asked.Clear(); answer = 2; Call("PickPreset", other); Check("switching the preset asks; Cancel stays", asked.Count == 1 && Get<Preset>("origin") == before && Dirty);
        asked.Clear(); answer = -1; Check("closing the question stays", !(bool)Call("MayLeave") && Dirty);
        answer = 0; string name = before.Name; Call("PickPreset", other); Preset now = Find(name); Check("Save writes and goes on", now != null && now.Own && now.Mounts[3].Clsid == w.Mounts[3].Clsid && Get<Preset>("origin").Name == other.Name && !Dirty);
        Call("PickStation", 3); Call("Clear"); bool changed = Dirty; answer = 1; Call("PickPreset", now); Check("Discard writes nothing", changed && !Dirty && Find(other.Name).Same(other));

        Call("New"); TextBox nb = Get<TextBox>("name"); nb.Text = "UI test"; Call("PickStation", 4); Choose("GBU-38"); Call("Mount_", true); Check("save new", (bool)Call("Save") && Find("UI test") != null && File.Exists(Path.Combine(pre, "A-10C_2.lua"))); Shot("3_new");
        Call("Duplicate"); Check("duplicate is a new preset", Dirty && nb.Text == "UI test copy"); answer = 1; asked.Clear(); Get<ItemList>("craftList"); Call("ShowCrafts", true); Pump(200); form.TopMost = true; form.Activate(); Pump(200); using (Bitmap sb = new Bitmap(form.Width, form.Height)) { using (Graphics sg = Graphics.FromImage(sb)) sg.CopyFromScreen(form.Location, Point.Empty, form.Size); sb.Save(Path.Combine(dir, "4_dropdown.png")); } form.TopMost = false; Get<ItemList>("craftList").Select(Get<Catalog>("catalog").Aircraft["UH-1H"], true); Call("TakeCraft"); Check("switching the aircraft asks", asked.Count == 1 && Get<Aircraft>("aircraft").Id == "UH-1H"); Shot("5_huey");
        Open("A-10C_2"); Call("PickPreset", Find("UI test")); answer = 0; Call("Delete"); Check("delete", Find("UI test") == null); nb.Text = ""; answer = 0; Check("no name: not saved", !(bool)Call("Save")); Call("Edit", Get<Preset>("origin"), false);

        int allowed = Get<Aircraft>("aircraft").Station(1).Weapons.Count; Call("PickStation", 1); answer = 1; MiniToggle risk = Get<MiniToggle>("risk"); MethodInfo click = typeof(Control).GetMethod("OnClick", Hidden); click.Invoke(risk, new object[] { EventArgs.Empty }); Check("override can be refused", !risk.On);
        answer = 0; click.Invoke(risk, new object[] { EventArgs.Empty }); Check("override on", risk.On); Choose("Mk-84"); Call("Mount_", false); Shot("6_override"); Check("weapon that is not allowed is mounted", Get<Preset>("work").Mounts.ContainsKey(1)); click.Invoke(risk, new object[] { EventArgs.Empty }); Check("override off", !risk.On);
        MiniToggle yolo = Get<MiniToggle>("yolo"); Func<int> offered = delegate { int c = 0; foreach (ListItem i in (List<ListItem>)typeof(ItemList).GetField("all", Hidden).GetValue(Get<ItemList>("weapons"))) if (i.Header == null) c++; return c; }; Call("PickStation", 1); int locked = offered();
        answer = 0; click.Invoke(risk, new object[] { EventArgs.Empty }); int own = offered(); HashSet<string> every = new HashSet<string>(); foreach (Station q in Get<Aircraft>("aircraft").Stations) foreach (Weapon q2 in q.Weapons) every.Add(q2.Clsid); Check("first switch: " + own + " weapons of the aircraft, locked " + locked, own == every.Count && own > locked);
        Weapon foreign = null; foreach (Weapon q in Get<Catalog>("catalog").Weapons.Values) if (!every.Contains(q.Clsid)) foreign = q; Station one = Get<Aircraft>("aircraft").Station(1); Check("first switch keeps weapons of others locked", !(bool)Call("May", one, foreign.Clsid));
        answer = 1; click.Invoke(yolo, new object[] { EventArgs.Empty }); Check("YOLO refused: first switch stays", !yolo.On && risk.On); answer = 0; click.Invoke(yolo, new object[] { EventArgs.Empty }); Check("YOLO: " + offered() + " weapons, first switch off", yolo.On && !risk.On && offered() == Get<Catalog>("catalog").Weapons.Count && (bool)Call("May", one, foreign.Clsid));
        Choose("AGM-154C"); Call("Mount_", true); Shot("6_yolo"); asked.Clear(); click.Invoke(risk, new object[] { EventArgs.Empty }); Check("back to the first switch without a question", asked.Count == 0 && risk.On && !yolo.On); click.Invoke(risk, new object[] { EventArgs.Empty }); Check("both off: list is locked again", offered() <= locked + 1 && !(bool)Call("May", one, foreign.Clsid)); Call("Edit", Get<Preset>("origin"), false);

        foreach (string t in new string[] { "F-16C_50", "FA-18C_hornet", "F-14B", "F-15ESE", "AH-64D_BLK_II", "Su-25T", "Ka-50_3", "SA342M", "MiG-29 Fulcrum", "Mirage-F1CE", "AJS37", "P-51D", "C-130J-30", "OH58D", "B-52H", "CHAP_TigerUHT", "B-17G" }) { Open(t); Shot("a_" + t.Replace(' ', '_')); }
        int n = 0; foreach (Aircraft x in Get<Catalog>("catalog").Aircraft.Values) { if (x.Stations.Count == 0) continue; Open(x.Id); foreach (Station s in x.Stations) Call("PickStation", s.Number); if (Dirty) Check("opening does not change anything: " + x.Id, false); n++; } Check("opened " + n + " aircraft", n > 140);
        Open("A-10C_2"); form.Size = form.MinimumSize; Shot("7_small"); form.WindowState = FormWindowState.Maximized; Shot("8_max"); form.WindowState = FormWindowState.Normal;
        typeof(MainForm).GetField("ask", Hidden).SetValue(form, real); System.Windows.Forms.Timer tm = new System.Windows.Forms.Timer(); tm.Interval = 400;
        tm.Tick += delegate { tm.Stop(); foreach (Form f in Application.OpenForms) if (f != form) { using (Bitmap b = new Bitmap(f.Width, f.Height)) { f.DrawToBitmap(b, new Rectangle(0, 0, b.Width, b.Height)); b.Save(Path.Combine(dir, "9_question.png")); } f.Close(); break; } }; Call("PickStation", 3); Call("Clear"); tm.Start(); Check("Esc in the question stays here", !(bool)Call("MayLeave"));
        typeof(MainForm).GetField("ask", Hidden).SetValue(form, fake); answer = 1; form.Close(); Console.WriteLine(fails == 0 ? "all passed" : fails + " FAILED"); return fails == 0 ? 0 : 1;
    }
}
