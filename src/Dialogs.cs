// FramedForm: borderless window with round corners, resize border and shadow (as in MissionScripting Manager, plus maximise).
// AskDialog: question with up to three buttons in the look of the app.
using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace LoadoutManager
{
    public class FramedForm : Form
    {
        protected const int CornerRadius = 16, Grip = 6;

        public FramedForm()
        {
            FormBorderStyle = FormBorderStyle.None; AutoScaleMode = AutoScaleMode.None; Font = new Font("Segoe UI", 9.5f);
            BackColor = Theme.Back; ForeColor = Theme.Text; Padding = new Padding(1); DoubleBuffered = true; SetStyle(ControlStyles.ResizeRedraw, true);
            try { Icon = new Icon(typeof(FramedForm).Assembly.GetManifestResourceStream("app.ico")); } catch { }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ClassStyle |= 0x20000;                      // CS_DROPSHADOW
                cp.Style |= 0x20000 | 0x10000 | 0x80000;       // WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU
                return cp;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            if (Width > 0 && Height > 0)
            {
                Region old = Region;
                if (WindowState == FormWindowState.Maximized) Region = null;
                else using (GraphicsPath p = new GraphicsPath())
                {
                    int d = CornerRadius * 2, w = Width, h = Height; p.AddArc(0, 0, d, d, 180, 90); p.AddArc(w - d, 0, d, d, 270, 90); p.AddArc(w - d, h - d, d, d, 0, 90); p.AddArc(0, h - d, d, d, 90, 90); p.CloseFigure();
                    Region = new Region(p);
                }
                if (old != null) old.Dispose();
            }
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e); if (WindowState == FormWindowState.Maximized) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (GraphicsPath p = Theme.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), CornerRadius - 0.5f)) using (Pen pen = new Pen(Theme.Border, 1.2f)) e.Graphics.DrawPath(pen, p);
        }

        [StructLayout(LayoutKind.Sequential)] struct MinMax { public Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x24)                                 // WM_GETMINMAXINFO: a maximised window leaves the taskbar free
            {
                base.WndProc(ref m); Screen s = Screen.FromHandle(Handle); MinMax i = (MinMax)Marshal.PtrToStructure(m.LParam, typeof(MinMax));
                i.MaxPosition = new Point(s.WorkingArea.X - s.Bounds.X, s.WorkingArea.Y - s.Bounds.Y); i.MaxSize = new Point(s.WorkingArea.Width, s.WorkingArea.Height);
                Marshal.StructureToPtr(i, m.LParam, false); return;
            }
            base.WndProc(ref m);
            if (m.Msg == 0x84 && (int)m.Result == 1 && WindowState == FormWindowState.Normal)   // WM_NCHITTEST on the client area
            {
                Point p = PointToClient(new Point((short)((long)m.LParam & 0xFFFF), (short)(((long)m.LParam >> 16) & 0xFFFF)));
                bool l = p.X < Grip, r = p.X >= ClientSize.Width - Grip, t = p.Y < Grip, b = p.Y >= ClientSize.Height - Grip;
                int hit = t && l ? 13 : t && r ? 14 : b && l ? 16 : b && r ? 17 : l ? 10 : r ? 11 : t ? 12 : b ? 15 : 0;
                if (hit != 0) m.Result = (IntPtr)hit;
            }
        }
        protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.StyleWindow(Handle); }
    }

    // Question in the look of the app. Answer: number of the button from the right (0 = the orange one), -1 = closed or Esc.
    class AskDialog : FramedForm
    {
        public int Answer = -1; readonly RoundButton first;
        public AskDialog(string title, string text, params string[] buttons)
        {
            Text = title; StartPosition = FormStartPosition.CenterParent; ShowInTaskbar = false; KeyPreview = true; const int W = 520;
            Font f = new Font("Segoe UI", 10f); int h = TextRenderer.MeasureText(text, f, new Size(W - 48, 0), TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix).Height + 6; ClientSize = new Size(W, h + 134);
            Label t = new Label(); t.Text = title; t.UseMnemonic = false; t.ForeColor = Theme.Orange; t.Font = new Font("Segoe UI Semibold", 12.5f); t.Bounds = new Rectangle(22, 16, W - 80, 28);
            Label s = new Label(); s.Text = text; s.UseMnemonic = false; s.ForeColor = Theme.Text; s.Font = f; s.Bounds = new Rectangle(23, 52, W - 46, h);
            Controls.Add(t); Controls.Add(s); int x = W - 22;
            for (int i = 0; i < buttons.Length; i++)
            {
                RoundButton b = new RoundButton(buttons[i], i == 0); int w = Math.Max(100, TextRenderer.MeasureText(buttons[i], b.Font).Width + 34), n = i; x -= w; b.Bounds = new Rectangle(x, h + 78, w, 36); x -= 10;
                b.Click += delegate { Answer = n; Close(); }; Controls.Add(b); if (i == 0) first = b;
            }
            MouseEventHandler move = delegate(object o, MouseEventArgs e) { if (e.Button == MouseButtons.Left) Header.Drag(this); }; t.MouseDown += move; s.MouseDown += move; MouseDown += move;
        }
        protected override void OnShown(EventArgs e) { base.OnShown(e); first.Focus(); }
        protected override void OnKeyDown(KeyEventArgs e) { base.OnKeyDown(e); if (e.KeyCode == Keys.Escape) Close(); }
    }
}
