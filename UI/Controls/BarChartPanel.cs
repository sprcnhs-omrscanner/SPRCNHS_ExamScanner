using System.Globalization;
using System.Text;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class BarChartPanel : Panel
    {
        private string[] labels = Array.Empty<string>();
        private int[] counts = Array.Empty<int>();
        private string caption = "";

        public BarChartPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        public void SetData(string[] newLabels, int[] newCounts, string newCaption)
        {
            labels = newLabels;
            counts = newCounts;
            caption = newCaption;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            if (labels.Length == 0) return;

            float scale = DeviceDpi / 96f;
            using var small = new Font("Segoe UI", 9f);
            using var bold = new Font("Segoe UI", 10f, FontStyle.Bold);
            using var gray = new SolidBrush(Color.FromArgb(95, 99, 104));
            using var dark = new SolidBrush(Color.FromArgb(32, 33, 36));
            using var bar = new SolidBrush(Color.FromArgb(66, 133, 244));

            g.DrawString(caption, small, gray, 4 * scale, 0);

            float top = 26 * scale;
            float bottom = Height - 24 * scale;
            float areaH = Math.Max(10, bottom - top);
            int max = Math.Max(1, counts.Max());
            float slot = (float)(Width - 8 * scale) / labels.Length;
            float barW = Math.Min(slot * 0.55f, 90 * scale);

            using var center = new StringFormat { Alignment = StringAlignment.Center };
            for (int i = 0; i < labels.Length; i++)
            {
                float x = 4 * scale + i * slot + (slot - barW) / 2f;
                float h = areaH * counts[i] / max;
                if (counts[i] > 0)
                    g.FillRectangle(bar, x, bottom - h, barW, h);
                g.DrawString(counts[i].ToString(), bold, dark, new RectangleF(x - 10, bottom - h - 20 * scale, barW + 20, 20 * scale), center);
                g.DrawString(labels[i], small, gray, new RectangleF(x - 20, bottom + 3 * scale, barW + 40, 20 * scale), center);
            }
            using var axis = new Pen(Color.FromArgb(200, 205, 215));
            g.DrawLine(axis, 4 * scale, bottom, Width - 4 * scale, bottom);
        }
    }
}
