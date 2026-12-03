using System;
using System.Drawing;
using System.Windows.Forms;

namespace JournalTrace.View.Util
{
    internal sealed class ThemeProgressBar : ProgressBar
    {
        internal void SetDark(bool dark)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, dark);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Rectangle bounds = ClientRectangle;
            if (bounds.Width < 2 || bounds.Height < 2)
                return;

            e.Graphics.Clear(Color.FromArgb(38, 42, 50));
            ControlPaint.DrawBorder(e.Graphics, bounds, Color.FromArgb(83, 91, 105), ButtonBorderStyle.Solid);
            double progress = (double)(Value - Minimum) / Math.Max(1, Maximum - Minimum);
            int width = (int)((bounds.Width - 2) * progress);
            using (var brush = new SolidBrush(Color.FromArgb(114, 161, 232)))
                e.Graphics.FillRectangle(brush, 1, 1, width, bounds.Height - 2);
        }
    }
}
