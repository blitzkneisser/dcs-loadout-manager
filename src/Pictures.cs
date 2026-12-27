// Front views of the aircraft and weapon symbols. They belong to Eagle Dynamics and are never part of this app: they are read from the
// DCS installation of the user and toned to the dark look. Without a picture an own simple outline is drawn.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;

namespace LoadoutManager
{
    class Pictures : IDisposable
    {
        readonly Dictionary<string, string> units = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase), weapons = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);

        readonly Dictionary<Bitmap, Rectangle> areas = new Dictionary<Bitmap, Rectangle>();
        public Rectangle Area(Bitmap b) { Rectangle r; return b != null && areas.TryGetValue(b, out r) ? r : new Rectangle(90, 60, 844, 330); }        // where the aircraft is in the picture

        public Pictures(string dcs, string saved)
        {
            if (dcs.Length == 0) return; string g = Path.Combine(dcs, "MissionEditor", "data", "images", "Loadout");
            foreach (string root in new string[] { Path.Combine(dcs, "CoreMods"), Path.Combine(dcs, "Mods"), saved.Length > 0 ? Path.Combine(saved, "Mods") : "" })
                if (root.Length > 0) foreach (string d in PresetStore.Find(root, "ImagesGUI", 4)) { Add(units, d); Add(weapons, d); }
            Add(units, Path.Combine(g, "Units")); Add(weapons, Path.Combine(g, "Weapon"));
        }
        static void Add(Dictionary<string, string> to, string dir) { try { foreach (string f in Directory.GetFiles(dir, "*.png")) to[Path.GetFileName(f)] = f; } catch { } }

        public Bitmap Unit(string name)
        {
            if (name.Length == 0) return null; Bitmap b; string f; if (cache.TryGetValue("u" + name, out b)) return b; b = null;
            if (units.TryGetValue(name, out f)) try { using (Bitmap src = new Bitmap(f)) b = Tone(src); } catch (Exception e) { Log.Write("picture " + f + ": " + e.Message); }
            cache["u" + name] = b; return b;
        }
        public Bitmap Weapon(string name)
        {
            if (name.Length == 0) return null; Bitmap b; string f; name = Path.GetFileName(name.Replace('\\', '/')); if (cache.TryGetValue("w" + name, out b)) return b; b = null;
            if (weapons.TryGetValue(name, out f)) try { using (Bitmap src = new Bitmap(f)) b = new Bitmap(src, 32, 32); } catch { }
            cache["w" + name] = b; return b;
        }

        // Backdrop of the picture becomes the panel colour, the aircraft a darker steel, its lines light, the numbers disappear in the badges of the app.
        Bitmap Tone(Bitmap src)
        {
            Bitmap b = new Bitmap(1024, 512, PixelFormat.Format32bppArgb); using (Graphics g = Graphics.FromImage(b)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawImage(src, 0, 0, 1024, 512); }
            BitmapData d = b.LockBits(new Rectangle(0, 0, 1024, 512), ImageLockMode.ReadWrite, PixelFormat.Format32bppArgb); int n = d.Stride * 512; byte[] p = new byte[n]; Marshal.Copy(d.Scan0, p, 0, n);
            Color back = Theme.Panel, body = Color.FromArgb(0x4A, 0x50, 0x58), line = Color.FromArgb(0xB4, 0xBC, 0xC6), num = Color.FromArgb(0xC8, 0xCC, 0xD4); double b0 = 0.299 * p[2] + 0.587 * p[1] + 0.114 * p[0]; if (b0 < 90 || b0 > 200) b0 = 149;
            int x0 = 1024, y0 = 512, x1 = 0, y1 = 0;
            for (int i = 0; i < n; i += 4)
            {
                double l = 0.299 * p[i + 2] + 0.587 * p[i + 1] + 0.114 * p[i]; Color c; if (l < b0 - 40 || l > b0 + 30) { int x = i % d.Stride / 4, y = i / d.Stride; if (x > 3 && x < 1020 && y > 3 && y < 508) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); } }
                if (l < b0 - 4) c = Mix(back, line, Math.Min(1, (b0 - 4 - l) / (b0 * 0.75))); else if (l > 212) c = Mix(body, num, Math.Min(1, (l - 212) / 30)); else c = Mix(back, body, Math.Max(0, Math.Min(1, (l - b0 - 4) / 40)));
                p[i] = c.B; p[i + 1] = c.G; p[i + 2] = c.R; p[i + 3] = 255;
            }
            Marshal.Copy(p, 0, d.Scan0, n); b.UnlockBits(d); if (x1 > x0 && y1 > y0) areas[b] = Rectangle.FromLTRB(x0, y0, x1 + 1, y1 + 1); return b;
        }
        static Color Mix(Color a, Color b, double t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }

        // Own outline for aircraft without a picture.
        public static void Outline(Graphics g, RectangleF r, bool heli)
        {
            float k = r.Width / 1024f, cx = r.X + r.Width / 2, y = r.Y + 280 * k;
            using (SolidBrush b = new SolidBrush(Color.FromArgb(0x4A, 0x50, 0x58))) using (Pen p = new Pen(Color.FromArgb(0xB4, 0xBC, 0xC6), 1.4f))
            {
                PointF[] wing = heli ? new PointF[] { new PointF(cx - 150 * k, y + 20 * k), new PointF(cx + 150 * k, y + 20 * k), new PointF(cx + 150 * k, y + 32 * k), new PointF(cx - 150 * k, y + 32 * k) }
                                     : new PointF[] { new PointF(cx, y + 24 * k), new PointF(cx + 400 * k, y - 6 * k), new PointF(cx + 400 * k, y + 2 * k), new PointF(cx, y + 50 * k), new PointF(cx - 400 * k, y + 2 * k), new PointF(cx - 400 * k, y - 6 * k) };
                g.FillPolygon(b, wing); g.DrawPolygon(p, wing);
                PointF[] fin = { new PointF(cx - 7 * k, y - 50 * k), new PointF(cx - 3 * k, y - 170 * k), new PointF(cx + 3 * k, y - 170 * k), new PointF(cx + 7 * k, y - 50 * k) }; g.FillPolygon(b, fin); g.DrawPolygon(p, fin);
                if (heli) g.DrawLine(p, cx - 430 * k, y - 170 * k, cx + 430 * k, y - 170 * k);
                RectangleF f = new RectangleF(cx - 62 * k, y - 62 * k, 124 * k, 140 * k); g.FillEllipse(b, f); g.DrawEllipse(p, f); g.DrawArc(p, cx - 34 * k, y - 48 * k, 68 * k, 60 * k, 180, 180);
            }
        }

        // Own small symbols for the kinds of weapons, used where no symbol of DCS is known.
        public static void Symbol(Graphics g, Rectangle r, string category, Color c)
        {
            SmoothingMode old = g.SmoothingMode; g.SmoothingMode = SmoothingMode.AntiAlias; float x = r.X, y = r.Y, w = r.Width, h = r.Height, m = y + h / 2;
            using (SolidBrush b = new SolidBrush(c)) using (Pen p = new Pen(c, Math.Max(1.4f, w / 16f)))
            {
                p.StartCap = p.EndCap = LineCap.Round;
                switch (category)
                {
                    case "Air-to-ground missiles": case "Air-to-air missiles":
                        float t = category[7] == 'g' || category.Contains("ground") ? 0.13f : 0.08f;
                        g.FillPolygon(b, new PointF[] { new PointF(x + w, m), new PointF(x + w * 0.84f, m - h * t), new PointF(x + w * 0.06f, m - h * t), new PointF(x + w * 0.06f, m + h * t), new PointF(x + w * 0.84f, m + h * t) });
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.3f, m), new PointF(x, m - h * 0.32f), new PointF(x, m + h * 0.32f) }); g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.72f, m), new PointF(x + w * 0.56f, m - h * 0.24f), new PointF(x + w * 0.56f, m + h * 0.24f) }); break;
                    case "Bombs": case "Guided bombs": case "Cluster bombs": case "Practice":
                        if (category == "Cluster bombs") { for (int i = 0; i < 3; i++) for (int k = 0; k < 2; k++) g.FillEllipse(b, x + w * (0.3f + 0.2f * i), m - h * 0.2f + k * h * 0.22f, w * 0.16f, h * 0.16f); g.DrawEllipse(p, x + w * 0.2f, m - h * 0.3f, w * 0.76f, h * 0.6f); }
                        else if (category == "Practice") g.DrawEllipse(p, x + w * 0.24f, m - h * 0.2f, w * 0.7f, h * 0.4f); else g.FillEllipse(b, x + w * 0.2f, m - h * 0.22f, w * 0.78f, h * 0.44f);
                        g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.4f, m), new PointF(x, m - h * 0.28f), new PointF(x, m + h * 0.28f) });
                        if (category == "Guided bombs") g.FillPolygon(b, new PointF[] { new PointF(x + w * 0.9f, m), new PointF(x + w * 0.74f, m - h * 0.34f), new PointF(x + w * 0.7f, m), new PointF(x + w * 0.74f, m + h * 0.34f) }); break;
                    case "Rockets": case "Guided rockets":
                        for (int i = -1; i <= 1; i++) { g.DrawLine(p, x + w * 0.08f, m + i * h * 0.24f, x + w * 0.8f, m + i * h * 0.24f); g.FillPolygon(b, new PointF[] { new PointF(x + w, m + i * h * 0.24f), new PointF(x + w * 0.78f, m + i * h * 0.24f - h * 0.08f), new PointF(x + w * 0.78f, m + i * h * 0.24f + h * 0.08f) }); } break;
                    case "Guns": g.FillRectangle(b, x, m - h * 0.16f, w * 0.5f, h * 0.32f); g.DrawLine(p, x + w * 0.5f, m - h * 0.07f, x + w * 0.96f, m - h * 0.07f); g.DrawLine(p, x + w * 0.5f, m + h * 0.07f, x + w * 0.96f, m + h * 0.07f); break;
                    case "Fuel tanks": using (GraphicsPath q = Theme.Round(new RectangleF(x + 1, m - h * 0.2f, w - 2, h * 0.4f), h * 0.2f)) g.DrawPath(p, q); g.DrawLine(p, x + w * 0.35f, m - h * 0.2f, x + w * 0.35f, m + h * 0.2f); g.DrawLine(p, x + w * 0.65f, m - h * 0.2f, x + w * 0.65f, m + h * 0.2f); break;
                    case "Pods": g.FillRectangle(b, x + 1, m - h * 0.16f, w * 0.66f, h * 0.32f); g.DrawEllipse(p, x + w * 0.62f, m - h * 0.2f, w * 0.34f, h * 0.4f); break;
                    case "Smoke and light": g.FillEllipse(b, x + w * 0.36f, m - h * 0.14f, w * 0.28f, h * 0.28f); for (int i = 0; i < 8; i++) { double a = i * Math.PI / 4; g.DrawLine(p, x + w / 2 + (float)Math.Cos(a) * w * 0.26f, m + (float)Math.Sin(a) * h * 0.26f, x + w / 2 + (float)Math.Cos(a) * w * 0.42f, m + (float)Math.Sin(a) * h * 0.42f); } break;
                    default: g.DrawRectangle(p, x + w * 0.15f, m - h * 0.22f, w * 0.7f, h * 0.44f); break;
                }
            }
            g.SmoothingMode = old;
        }
        public void Dispose() { foreach (Bitmap b in cache.Values) if (b != null) b.Dispose(); cache.Clear(); }
    }
}
