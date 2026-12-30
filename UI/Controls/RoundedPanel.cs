using System.ComponentModel;
using System.Drawing.Drawing2D;

namespace OMR_Form
{
    /// <summary>
    /// A panel with rounded corners (the white "card" look of the sign-in and welcome screens).
    /// The corners are cut by giving the panel a rounded Region, and re-cut whenever it is resized.
    /// </summary>
    internal sealed class RoundedPanel : Panel
    {
        private int cornerRadius = 24;

        [DesignerSerializationVisibility(DesignerSerializationVisibility.Visible)]
        public int CornerRadius
        {
            get => cornerRadius;
            set { cornerRadius = Math.Max(0, value); ApplyRegion(); }
        }

        public RoundedPanel()
        {
            DoubleBuffered = true;
            BackColor = Color.White;
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            ApplyRegion();
        }

        private void ApplyRegion()
        {
            if (Width <= 0 || Height <= 0) return;

            int d = Math.Min(cornerRadius * 2, Math.Min(Width, Height));
            using var path = new GraphicsPath();
            if (d <= 0)
            {
                path.AddRectangle(new Rectangle(0, 0, Width, Height));
            }
            else
            {
                path.AddArc(0, 0, d, d, 180, 90);
                path.AddArc(Width - d, 0, d, d, 270, 90);
                path.AddArc(Width - d, Height - d, d, d, 0, 90);
                path.AddArc(0, Height - d, d, d, 90, 90);
                path.CloseFigure();
            }

            Region?.Dispose();
            Region = new Region(path);
        }
    }
}
