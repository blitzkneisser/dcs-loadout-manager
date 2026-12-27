// Small controls of this app: mission chips, aircraft drop-down button, weapon description.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LoadoutManager
{
    // Row of switches: for which missions the Mission Editor offers the preset. "All" stands for task -1.
    class MissionChips : Control
    {
        readonly List<KeyValuePair<int, string>> items = new List<KeyValuePair<int, string>>(); readonly List<Rectangle> rects = new List<Rectangle>(); List<int> tasks = new List<int>(); int hover = -1; public event EventHandler Changed;
        public MissionChips() { Font = new Font("Segoe UI", 8.5f); SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); }
        public List<int> Tasks { get { return tasks; } }
        public void Set(Aircraft a, List<int> t)
        {
            tasks = new List<int>(t); items.Clear(); items.Add(new KeyValuePair<int, string>(-1, "All missions")); if (a != null) items.AddRange(a.Missions);
            foreach (int k in t) if (!items.Exists(delegate(KeyValuePair<int, string> i) { return i.Key == k; })) items.Add(new KeyValuePair<int, string>(k, PresetStore.MissionName(k))); Place(); Invalidate();
        }
        void Place() { rects.Clear(); int x = 0, y = 0; foreach (KeyValuePair<int, string> i in items) { int w = TextRenderer.MeasureText(i.Value, Font).Width + 14; if (x + w > Width && x > 0) { x = 0; y += 27; } rects.Add(new Rectangle(x, y, w, 23)); x += w + 5; } }
        public int NeededHeight { get { Place(); return rects.Count == 0 ? 24 : rects[rects.Count - 1].Bottom + 2; } }
        protected override void OnSizeChanged(EventArgs e) { base.OnSizeChanged(e); Place(); }
        int At(Point p) { for (int i = 0; i < rects.Count; i++) if (rects[i].Contains(p)) return i; return -1; }
        protected override void OnMouseMove(MouseEventArgs e) { base.OnMouseMove(e); int h = At(e.Location); if (h != hover) { hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Invalidate(); } }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e); int i = At(e.Location); if (i < 0) return; int k = items[i].Key;
            if (k == -1) { bool on = tasks.Contains(-1); tasks.Clear(); if (!on) tasks.Add(-1); } else { tasks.Remove(-1); if (!tasks.Remove(k)) tasks.Add(k); }
            Invalidate(); if (Changed != null) Changed(this, EventArgs.Empty);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.Behind(this)); g.SmoothingMode = SmoothingMode.AntiAlias; bool all = tasks.Contains(-1);
            for (int i = 0; i < rects.Count; i++)
            {
                bool on = tasks.Contains(items[i].Key), soft = all && !on; Rectangle r = rects[i];
                using (GraphicsPath p = Theme.Round(new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), 11)) { using (SolidBrush b = new SolidBrush(on ? Theme.Orange : i == hover ? Theme.CardHover : Theme.Field)) g.FillPath(b, p); using (Pen pen = new Pen(on || i == hover ? Theme.Orange : Theme.Border)) g.DrawPath(pen, p); }
                TextRenderer.DrawText(g, items[i].Value, Font, r, on ? Theme.Ink : soft ? Theme.Dim : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }
    }

    // Looks like a drop-down list; the list itself is a panel of the main window with a search box.
    class DropButton : Control
    {
        bool hover; public string Sub = ""; public bool Open;
        public DropButton() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter || e.KeyCode == Keys.Down) { e.Handled = true; OnClick(EventArgs.Empty); } }
        protected override bool IsInputKey(Keys k) { return k == Keys.Down || k == Keys.Enter || base.IsInputKey(k); }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(Theme.Behind(this)); g.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), 10)) { using (SolidBrush b = new SolidBrush(Theme.Field)) g.FillPath(b, p); using (Pen pen = new Pen(hover || Open || Focused ? Theme.Orange : Theme.Border)) g.DrawPath(pen, p); }
            int x = Width - 24, y = Height / 2; using (SolidBrush b = new SolidBrush(Theme.Orange)) g.FillPolygon(b, Open ? new Point[] { new Point(x, y + 3), new Point(x + 12, y + 3), new Point(x + 6, y - 4) } : new Point[] { new Point(x, y - 3), new Point(x + 12, y - 3), new Point(x + 6, y + 4) });
            using (Font f = new Font("Segoe UI Semibold", 11f)) TextRenderer.DrawText(g, Text, f, new Rectangle(10, 5, Width - 38, 22), Theme.Text, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            using (Font f = new Font("Segoe UI", 8f)) TextRenderer.DrawText(g, Sub, f, new Rectangle(11, 26, Width - 38, 16), Theme.Dim, TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }
    }

    // What the selected weapon does.
    class InfoPanel : ScrollArea
    {
        Weapon w; string note = ""; bool warn; readonly Font head = new Font("Segoe UI Semibold", 10f), lab = new Font("Segoe UI Semibold", 7.5f); const TextFormatFlags Wrap = TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl;
        public Weapon Weapon { get { return w; } }
        public void Show_(Weapon weapon, string n, bool warning) { if (w != weapon) Offset = 0; w = weapon; note = n; warn = warning; Invalidate(); }
        public static string KgText(double kg) { return kg <= 0 ? "" : kg.ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " kg  /  " + (kg * 2.20462).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " lb"; }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(BackColor); int width = Inner - 14;
            if (w == null) { TextRenderer.DrawText(g, "Click a weapon to see what it does.", Font, new Rectangle(8, 8, width, 40), Theme.Dim, Wrap); Total = 0; return; }
            int y = 6 - Offset; y = Text_(g, w.Name, head, Theme.Orange, y, width) + 2;
            if (note.Length > 0) y = Text_(g, note, Font, warn ? Theme.Bad : Theme.Good, y, width) + 2;
            WeaponInfo i = w.Info; string kg = KgText(w.Kg);
            foreach (string[] r in new string[][] { new string[] { "EFFECT", i.Effect }, new string[] { "GUIDANCE", i.Guidance }, new string[] { "BEST AGAINST", i.Best }, new string[] { "NEEDS", i.Needs }, new string[] { "WEIGHT", kg } })
            { if (r[1].Length == 0 || r[1] == "-") continue; if (r[0] == "BEST AGAINST" && (i.Category == "Pods" || i.Category == "Fuel tanks" || i.Category == "Other" || i.Category == "Practice" || i.Category == "Smoke and light")) r[0] = "BEST FOR"; y += 5; TextRenderer.DrawText(g, r[0], lab, new Point(5, y), Theme.Dim); y = Text_(g, r[1], Font, Theme.Text, y + 14, width); }
            int t = y + Offset + 6; if (t != Total) { Total = t; Clamp(); Invalidate(); } DrawBar(g);
        }
        static int Text_(Graphics g, string s, Font f, Color c, int y, int w) { int h = TextRenderer.MeasureText(s, f, new Size(w, 0), Wrap).Height; TextRenderer.DrawText(g, s, f, new Rectangle(8, y, w, h), c, Wrap); return y + h; }
    }
}
