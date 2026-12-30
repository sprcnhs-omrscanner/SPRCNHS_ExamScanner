using System.ComponentModel;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace OMR_Form
{
    /// <summary>
    /// One student shown like a Google Drive folder: a coloured folder with an initials avatar,
    /// and the profile (name, grade & section, LRN) written underneath.
    /// Everything is drawn in proportion to the card width, so it stays neat at 4, 6 or 8 cards per row.
    /// </summary>
    internal sealed class StudentCard : Control
    {
        private static readonly Color[] Palette =
        {
            Color.FromArgb(138, 180, 248),  // blue
            Color.FromArgb(129, 201, 149),  // green
            Color.FromArgb(253, 214, 99),   // yellow
            Color.FromArgb(242, 139, 130),  // red
            Color.FromArgb(197, 138, 249),  // purple
            Color.FromArgb(255, 175, 100),  // orange
            Color.FromArgb(115, 206, 208),  // teal
            Color.FromArgb(247, 152, 190)   // pink
        };

        private bool selected;
        private bool hover;

        public Student Student { get; }

        [Browsable(false)]
        [DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
        public bool Selected
        {
            get => selected;
            set
            {
                if (selected == value) return;
                selected = value;
                Invalidate();
            }
        }

        public StudentCard(Student student)
        {
            Student = student;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.White;
            Cursor = Cursors.Hand;
        }

        // ---------- sizing ----------

        private static float Pad(int width) => width * 0.08f;

        public static int HeightFor(int width, float dpiScale)
        {
            float pad = Pad(width);
            float folderH = (width - 2 * pad) * 0.66f;
            float fontPx = 10f * dpiScale * 96f / 72f;
            float text = 3 * fontPx * 1.45f;
            return (int)Math.Ceiling(pad + folderH + pad * 0.6f + text + pad * 0.8f);
        }

        public void ApplyWidth(int width)
        {
            var size = new Size(width, HeightFor(width, DeviceDpi / 96f));
            if (Size != size) Size = size;
        }

        // ---------- hover ----------

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            hover = false;
            Invalidate();
        }

        // ---------- painting ----------

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.Clear(BackColor);

            float scale = DeviceDpi / 96f;
            float w = Width;
            float pad = Pad(Width);

            // tile (selected / hover), like Drive
            var tile = new RectangleF(1, 1, Width - 3, Height - 3);
            if (selected || hover)
            {
                using var path = RoundRect(tile, Math.Max(8f * scale, w * 0.06f));
                using var fill = new SolidBrush(selected ? Color.FromArgb(232, 240, 254) : Color.FromArgb(243, 245, 247));
                g.FillPath(fill, path);
                if (selected)
                {
                    using var pen = new Pen(Color.FromArgb(26, 115, 232), Math.Max(2f, 2f * scale));
                    g.DrawPath(pen, path);
                }
            }

            // folder: a darker tab, then the lighter body on top
            float folderW = w - 2 * pad;
            float folderH = folderW * 0.66f;
            var folder = new RectangleF(pad, pad, folderW, folderH);
            Color body = Palette[Math.Abs(Student.Id) % Palette.Length];
            Color tab = Darken(body, 0.10f);
            float tabH = folder.Height * 0.16f;
            float r = folder.Height * 0.10f;

            using (var tabBrush = new SolidBrush(tab))
            using (var tabPath = RoundRect(new RectangleF(folder.X, folder.Y, folder.Width * 0.40f, tabH * 2.2f), r))
                g.FillPath(tabBrush, tabPath);

            var bodyRect = new RectangleF(folder.X, folder.Y + tabH, folder.Width, folder.Height - tabH);
            using (var bodyBrush = new SolidBrush(body))
            using (var bodyPath = RoundRect(bodyRect, r))
                g.FillPath(bodyBrush, bodyPath);

            // initials avatar
            float d = bodyRect.Height * 0.62f;
            var circle = new RectangleF(bodyRect.X + (bodyRect.Width - d) / 2f,
                                        bodyRect.Y + (bodyRect.Height - d) / 2f, d, d);
            using (var white = new SolidBrush(Color.FromArgb(235, 255, 255, 255)))
                g.FillEllipse(white, circle);
            using (var initFont = new Font("Segoe UI", Math.Max(8f, d * 0.40f), FontStyle.Bold, GraphicsUnit.Pixel))
            using (var initBrush = new SolidBrush(Darken(body, 0.50f)))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(Initials(Student), initFont, initBrush, circle, center);

            // profile text under the folder
            float fontPx = 10f * scale * 96f / 72f;
            float lineH = fontPx * 1.45f;
            float x = pad;
            float ty = folder.Bottom + pad * 0.6f;
            float tw = w - 2 * pad;

            using var nameFont = new Font("Segoe UI", fontPx * 1.05f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var subFont = new Font("Segoe UI", fontPx * 0.88f, FontStyle.Regular, GraphicsUnit.Pixel);
            using var dark = new SolidBrush(Color.FromArgb(32, 33, 36));
            using var gray = new SolidBrush(Color.FromArgb(95, 99, 104));
            using var fmt = new StringFormat
            {
                Trimming = StringTrimming.EllipsisCharacter,
                FormatFlags = StringFormatFlags.NoWrap,
                LineAlignment = StringAlignment.Center
            };

            g.DrawString(Student.Name, nameFont, dark, new RectangleF(x, ty, tw, lineH), fmt);
            g.DrawString(GradeAndSection(), subFont, gray, new RectangleF(x, ty + lineH, tw, lineH), fmt);
            g.DrawString(Student.Lrn.Length > 0 ? "LRN " + Student.Lrn : "No LRN yet",
                         subFont, gray, new RectangleF(x, ty + 2 * lineH, tw, lineH), fmt);
        }

        private string GradeAndSection()
        {
            string grade = Student.GradeLevel;
            string section = Student.Section;
            if (grade.Length == 0 && section.Length == 0) return "No grade or section yet";
            if (section.Length == 0) return grade;
            if (grade.Length == 0) return "Section " + section;
            return grade + " - " + section;
        }

        /// First letter of the first name + first letter of the last name ("Dela Cruz, Juan C." -> "JD").
        private static string Initials(Student s)
        {
            string f = s.FirstName.Trim();
            string l = s.LastName.Trim();
            string a = f.Length > 0 ? f.Substring(0, 1) : "";
            string b = l.Length > 0 ? l.Substring(0, 1) : "";
            string both = (a + b).ToUpperInvariant();
            return both.Length > 0 ? both : "?";
        }

        private static Color Darken(Color c, float amount) =>
            Color.FromArgb(c.A, (int)(c.R * (1 - amount)), (int)(c.G * (1 - amount)), (int)(c.B * (1 - amount)));

        private static GraphicsPath RoundRect(RectangleF r, float radius)
        {
            float d = Math.Max(1f, Math.Min(radius * 2f, Math.Min(r.Width, r.Height)));
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
