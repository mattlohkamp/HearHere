using System;
using System.Drawing;
using System.Windows.Forms;

namespace HearHere
{
    // Small click-through label at the bottom of the Explorer window. Never takes focus.
    public sealed class Hud : Form
    {
        string line1 = "", line2 = "";
        readonly Font big = new Font("Segoe UI Semibold", 11f), small = new Font("Segoe UI", 9f);

        public Hud()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(32, 32, 36);
            DoubleBuffered = true;
            Opacity = 0.94;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x8;   // no-activate, tool window, transparent, topmost
                return p;
            }
        }

        public void Present(IntPtr over, string a, string b, Rectangle nameBox)
        {
            if (a != line1 || b != line2)
            {
                line1 = a; line2 = b;
                Size s1 = TextRenderer.MeasureText(a, big), s2 = TextRenderer.MeasureText(b, small);
                Size = new Size(Math.Min(900, Math.Max(s1.Width, s2.Width) + 28), s1.Height + s2.Height + 20);
                Invalidate();
            }
            Native.RECT r;
            if (!Native.GetWindowRect(over, out r)) { }
            else if (!nameBox.IsEmpty)           // Open window: bottom left, clear of the list and the name box
                Location = new Point(r.Left + 14, nameBox.Bottom + 6);
            else
                Location = new Point((r.Left + r.Right - Width) / 2, r.Bottom - Height - 48);
            if (!Visible) Show();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            TextFormatFlags f = TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
            int h = TextRenderer.MeasureText(line1, big).Height;
            TextRenderer.DrawText(e.Graphics, line1, big, new Rectangle(14, 9, Width - 28, h), Color.White, f);
            TextRenderer.DrawText(e.Graphics, line2, small, new Rectangle(14, 10 + h, Width - 28, Height - h - 12),
                Color.FromArgb(190, 190, 200), f);
        }
    }
}
