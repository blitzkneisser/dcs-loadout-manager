// The aircraft from the front with its stations: a badge at each place on the picture and a box with the weapon below it.
// Left and right are as in DCS: seen from the front, so station 1 (left wing) is on the right.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace LoadoutManager
{
    class StationView : Control
    {
        public Aircraft Aircraft; public Preset Preset; public Pictures Pictures; public Catalog Catalog; public int Selected = -1; int hover = -1;
        public event Action<int> Picked; readonly ToolTip tip = new ToolTip(); const int Gap = 6;
        readonly Font small = new Font("Segoe UI", 8f), num = new Font("Segoe UI Semibold", 8.5f), badge = new Font("Segoe UI Semibold", 8f);

        public StationView() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.Selectable, true); BackColor = Theme.Panel; tip.InitialDelay = 500; tip.AutoPopDelay = 12000; }

        int Rows { get { return Aircraft == null ? 1 : Math.Max(1, (int)Math.Ceiling(Aircraft.Stations.Count / (double)Math.Max(1, Math.Min(PerRow, Aircraft.Stations.Count)))); } }
        int PerRow { get { int n = Aircraft == null ? 1 : Aircraft.Stations.Count, max = Math.Max(1, (Width + Gap) / (96 + Gap)); return n <= max ? n : (int)Math.Ceiling(n / Math.Ceiling(n / (double)max)); } }
        int BoxH { get { return Math.Max(42, Math.Min(86, (Height * 48 / 100) / Rows - Gap)); } }
        // The part of the picture with the aircraft and its stations fills the space above the boxes; k = size of a pixel of the picture.
        RectangleF Part
        {
            get
            {
                Bitmap b = Pictures == null ? null : Pictures.Unit(Aircraft.Picture); RectangleF r = Pictures == null ? new RectangleF(90, 60, 844, 330) : (RectangleF)Pictures.Area(b);
                foreach (Station s in Aircraft.Stations) if (s.X >= 0) r = RectangleF.Union(r, new RectangleF(s.X - 16, s.Y - 14, 32, 28)); r.Inflate(6, 6); return RectangleF.Intersect(r, new RectangleF(0, 0, 1024, 512));
            }
        }
        RectangleF Space { get { return new RectangleF(0, 20, Width, Math.Max(1, Height - Rows * (BoxH + Gap) - 26)); } }
        float K { get { RectangleF p = Part, s = Space; return Math.Min(1.25f, Math.Min(s.Width / p.Width, s.Height / p.Height)); } }
        PointF At(float x, float y) { RectangleF p = Part, s = Space; float k = K; return new PointF(s.X + s.Width / 2 + (x - p.X - p.Width / 2) * k, s.Y + s.Height / 2 + (y - p.Y - p.Height / 2) * k); }
        Rectangle Box(int i)
        {
            int n = Aircraft.Stations.Count, per = PerRow, row = i / per, inRow = Math.Min(per, n - row * per), w = Math.Min(150, (Width + Gap) / per - Gap), x0 = (Width - inRow * (w + Gap) + Gap) / 2;
            return new Rectangle(x0 + (i - row * per) * (w + Gap), Height - (Rows - row) * (BoxH + Gap) + Gap - 1, w, BoxH);
        }
        static string Mark(Station s) { return s.Title.Length > 5 ? s.Number.ToString() : s.Title; }
        // Badges at the places on the picture, moved apart where they would cover each other.
        Dictionary<int, RectangleF> Badges()
        {
            Dictionary<int, RectangleF> d = new Dictionary<int, RectangleF>(); if (K < 0.15f) return d; List<int> n = new List<int>(); float k = Math.Max(0.8f, Math.Min(1.1f, K * 1.5f));
            foreach (Station s in Aircraft.Stations) if (s.X >= 0) { PointF p = At(s.X, s.Y); float w = (Mark(s).Length < 2 ? 18 : 10 + 7 * Mark(s).Length) * k; d[s.Number] = new RectangleF(p.X - w / 2, p.Y - 9 * k, w, 18 * k); n.Add(s.Number); }
            for (int round = 0; round < 60; round++)
            {
                bool moved = false;
                for (int i = 0; i < n.Count; i++) for (int j = i + 1; j < n.Count; j++)
                {
                    RectangleF a = d[n[i]], b = d[n[j]]; float ox = Math.Min(a.Right, b.Right) - Math.Max(a.X, b.X) + 1, oy = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Y, b.Y) + 1; if (ox <= 0 || oy <= 0) continue; moved = true;
                    if (ox < oy) { float m = ox / 2 + 0.2f; if (a.X + a.Width / 2 > b.X + b.Width / 2) m = -m; a.X -= m; b.X += m; } else { float m = oy / 2 + 0.2f; if (a.Y > b.Y) m = -m; a.Y -= m; b.Y += m; } d[n[i]] = a; d[n[j]] = b;
                }
                foreach (int i in n) { RectangleF b = d[i]; float y = Math.Max(Space.Y, Math.Min(Space.Bottom + 4 - b.Height, b.Y)); if (y != b.Y) { b.Y = y; d[i] = b; moved = true; } }
                if (!moved) break;
            }
            return d;
        }

        int Hit(Point p)
        {
            if (Aircraft == null) return -1;
            for (int i = 0; i < Aircraft.Stations.Count; i++) if (Box(i).Contains(p)) return Aircraft.Stations[i].Number;
            if (p.Y < Space.Bottom + 6) foreach (KeyValuePair<int, RectangleF> b in Badges()) if (b.Value.Contains(p)) return b.Key;
            return -1;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); int h = Hit(e.Location); if (h == hover) return; hover = h; Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; Mount m = null; if (h >= 0 && Preset != null) Preset.Mounts.TryGetValue(h, out m);
            tip.SetToolTip(this, h < 0 ? "" : "Station " + Aircraft.Station(h).Title + ": " + (m == null ? "empty" : Catalog.Find(m.Clsid).Name)); Invalidate();
        }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = -1; Invalidate(); }
        protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); Focus(); int h = Hit(e.Location); if (h < 0) return; if (Picked != null) Picked(h); }
        protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e); int step = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : 0; if (step == 0 || Aircraft == null || Picked == null) return;
            int i = Aircraft.Stations.FindIndex(delegate(Station s) { return s.Number == Selected; }) + step; if (i >= 0 && i < Aircraft.Stations.Count) Picked(Aircraft.Stations[i].Number);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics; g.Clear(BackColor); if (Aircraft == null || Preset == null) return; g.SmoothingMode = SmoothingMode.AntiAlias; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            Bitmap b = Pictures == null ? null : Pictures.Unit(Aircraft.Picture); float k = K; RectangleF part = Part; PointF o = At(part.X, part.Y), zero = At(0, 0); Dictionary<int, RectangleF> badges = Badges();
            if (b != null) g.DrawImage(b, new RectangleF(o.X, o.Y, part.Width * k, part.Height * k), part, GraphicsUnit.Pixel); else Pictures.Outline(g, new RectangleF(zero.X, zero.Y, 1024 * k, 512 * k), Aircraft.Helicopter);
            if (b != null) foreach (int[] c in Aircraft.Covers) { PointF p = At(c[0], c[1]); using (SolidBrush q = new SolidBrush(BackColor)) g.FillRectangle(q, p.X - 13 * k, p.Y - 11 * k, 26 * k, 22 * k); }
            if (b != null) foreach (Station s in Aircraft.Stations) if (badges.ContainsKey(s.Number)) { PointF p = At(s.X, s.Y); RectangleF q = badges[s.Number]; if (Math.Abs(q.X + q.Width / 2 - p.X) + Math.Abs(q.Y + q.Height / 2 - p.Y) > 4) using (SolidBrush w = new SolidBrush(BackColor)) g.FillRectangle(w, p.X - 9 * k, p.Y - 9 * k, 18 * k, 18 * k); }        // the number of the picture under a badge that moved away
            bool rear = Aircraft.Id == "OH58D", side = Aircraft.Id.StartsWith("SA342");         // all other pictures show the aircraft from the front
            if (!side) { TextRenderer.DrawText(g, rear ? "left side" : "right side", small, new Point(4, 2), Theme.Dim); TextRenderer.DrawText(g, rear ? "right side" : "left side", small, new Rectangle(Width - 84, 2, 80, 18), Theme.Dim, TextFormatFlags.Right); }
            for (int i = 0; i < Aircraft.Stations.Count; i++)
            {
                Station s = Aircraft.Stations[i]; Mount m; Preset.Mounts.TryGetValue(s.Number, out m); bool bad = m != null && Aircraft.Known && !s.Allows(m.Clsid), sel = s.Number == Selected, hot = s.Number == hover; Weapon w = m == null ? null : Catalog.Find(m.Clsid);
                if (badges.ContainsKey(s.Number))
                {
                    RectangleF q = badges[s.Number]; using (GraphicsPath p = Theme.Round(q, q.Height / 2 - 1))
                    { using (SolidBrush f = new SolidBrush(sel ? Theme.Orange : m != null ? Theme.OrangeDim : Theme.Card)) g.FillPath(f, p); using (Pen pen = new Pen(bad ? Theme.Bad : sel || hot || m != null ? Theme.Orange : Theme.Dim, 1.2f)) g.DrawPath(pen, p); }
                    TextRenderer.DrawText(g, Mark(s), badge, Rectangle.Round(new RectangleF(q.X - 4, q.Y, q.Width + 9, q.Height)), sel ? Theme.Ink : Theme.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
                }
                Rectangle x = Box(i);
                using (GraphicsPath p = Theme.Round(new RectangleF(x.X + 0.5f, x.Y + 0.5f, x.Width - 1, x.Height - 1), 8))
                { using (SolidBrush f = new SolidBrush(sel || hot ? Theme.CardHover : m != null ? Theme.Card : Theme.Back)) g.FillPath(f, p); using (Pen pen = new Pen(sel ? Theme.Orange : bad ? Theme.Bad : hot ? Theme.Dim : Theme.Border, sel ? 1.6f : 1f)) g.DrawPath(pen, p); }
                TextRenderer.DrawText(g, s.Title, num, new Rectangle(x.X + 5, x.Y + 3, x.Width - 34, 17), sel ? Theme.Orange : Theme.Dim, TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                if (w == null) { TextRenderer.DrawText(g, "empty", small, new Rectangle(x.X, x.Y + 18, x.Width, x.Height - 22), sel || hot ? Theme.Dim : Theme.Border, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter); continue; }
                Rectangle ir = new Rectangle(x.Right - 27, x.Y + 3, 22, 18); Bitmap sym = Pictures == null ? null : Pictures.Weapon(w.Picture);
                if (sym != null) g.DrawImage(sym, new Rectangle(x.Right - 27, x.Y + 2, 22, 22)); else Pictures.Symbol(g, ir, w.Info.Category, bad ? Theme.Bad : Theme.Orange);
                TextRenderer.DrawText(g, w.Name, small, new Rectangle(x.X + 4, x.Y + 22, x.Width - 7, x.Height - 25), bad ? Theme.Bad : Theme.Text, TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.TextBoxControl);
            }
        }
        protected override void Dispose(bool d) { if (d) { tip.Dispose(); small.Dispose(); num.Dispose(); badge.Dispose(); } base.Dispose(d); }
    }
}
