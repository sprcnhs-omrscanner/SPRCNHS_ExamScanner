namespace OMR_Form
{
    /// <summary>
    /// Small helpers so our forms look right at any Windows display scale (100%, 125%, 150% ...).
    /// The trick: don't place things at fixed pixel positions. Let flow panels size themselves from the font.
    /// </summary>
    internal static class UiHelper
    {
        /// Converts a "design pixel" (96 dpi) to real pixels on this screen. Use for widths/heights you must set by hand.
        public static int Px(Control c, int designPixels) =>
            (int)Math.Round(designPixels * c.DeviceDpi / 96.0);

        /// Items side by side, the row grows to fit them.
        public static FlowLayoutPanel Row(params Control[] items)
        {
            var p = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Margin = Padding.Empty
            };
            p.Controls.AddRange(items);
            return p;
        }

        /// Adds a control as a full-width row in a one-column table layout.
        public static void AddRow(TableLayoutPanel table, Control control)
        {
            int row = table.RowCount++;
            table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            table.Controls.Add(control, 0, row);
        }

        /// A caption above an input box.
        public static FlowLayoutPanel Field(string caption, Control input, int width)
        {
            var p = new FlowLayoutPanel
            {
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, 0, 16, 0)
            };
            p.Controls.Add(new Label { Text = caption, AutoSize = true, Margin = new Padding(0, 0, 0, 2) });
            if (width > 0) input.Width = width;      // 0 = let the control size itself (buttons, auto-sizing rows)
            input.Margin = Padding.Empty;
            p.Controls.Add(input);
            return p;
        }

        /// A button that is always wide enough for its text. UseMnemonic=false so "&" prints as "&".
        public static void StyleButton(Button b, string text, bool primary = false)
        {
            b.Text = text;
            b.UseMnemonic = false;
            b.AutoSize = true;
            b.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            b.Padding = new Padding(10, 4, 10, 4);
            b.Margin = new Padding(0, 0, 10, 0);
            b.FlatStyle = FlatStyle.Flat;
            b.Cursor = Cursors.Hand;
            if (primary)
            {
                b.BackColor = Color.FromArgb(0, 200, 80);
                b.ForeColor = Color.White;
                b.FlatAppearance.BorderSize = 0;
            }
            else
            {
                b.BackColor = Color.White;
                b.ForeColor = Color.FromArgb(15, 23, 42);
                b.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 215);
            }
        }

        /// A slim banner / hairline divider that visually separates academic terms across forms.
        public static Panel TermDivider(string title, string? subtitle = null, Color? accent = null)
        {
            Color lineColor = Color.FromArgb(203, 213, 225);
            Color accentColor = accent ?? Color.FromArgb(15, 23, 42);

            var panel = new Panel
            {
                Height = 32,
                BackColor = Color.FromArgb(241, 245, 249),
                Margin = new Padding(0, 0, 0, 4)
            };

            var strip = new Panel
            {
                Dock = DockStyle.Left,
                Width = 4,
                BackColor = accentColor
            };

            var lblTitle = new Label
            {
                Text = title,
                AutoSize = true,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = accentColor,
                Location = new Point(12, 7)
            };

            var lblSub = new Label
            {
                Text = subtitle ?? "",
                AutoSize = true,
                Font = new Font("Segoe UI", 9f),
                ForeColor = Color.FromArgb(100, 116, 139),
                Location = new Point(12, 8)
            };

            panel.Controls.Add(strip);
            panel.Controls.Add(lblTitle);
            if (!string.IsNullOrWhiteSpace(subtitle))
                panel.Controls.Add(lblSub);

            panel.Layout += (s, e) =>
            {
                lblSub.Left = lblTitle.Right + 10;
                lblSub.Visible = lblSub.Right < panel.Width - 12;
            };

            panel.Paint += (s, e) =>
            {
                using var pen = new Pen(lineColor);
                e.Graphics.DrawLine(pen, 0, panel.Height - 1, panel.Width, panel.Height - 1);
            };

            return panel;
        }

        /// If the window is bigger than the screen's usable area (small laptops, high scaling), shrink it to fit.
        public static void FitToScreen(Form f)
        {
            f.Load += (s, e) =>
            {
                Rectangle wa = Screen.FromControl(f).WorkingArea;
                int w = Math.Min(f.Width, wa.Width);
                int h = Math.Min(f.Height, wa.Height);
                if (w != f.Width || h != f.Height)
                {
                    f.Size = new Size(w, h);
                    f.Location = new Point(wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - h) / 2);
                }
            };
        }
    }
}
