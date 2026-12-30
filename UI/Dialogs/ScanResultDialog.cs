using OMR_Form.Services;

namespace OMR_Form
{
    internal enum ScanChoice { Discard, SaveOnly, SaveAndApply }

    /// <summary>
    /// Shown right after a sheet is scanned from a student's profile. Nothing is saved until the teacher chooses:
    /// look at the graded image and the notes first, then Save, Save and use as grade, or Discard.
    /// </summary>
    internal sealed class ScanResultDialog : Form
    {
        public ScanChoice Choice { get; private set; } = ScanChoice.Discard;

        public ScanResultDialog(Student student, string examTitle, OmrResult result, int pageCount,
                                string fileName, double? existingGrade)
        {
            Icon = AssetLoader.AppIcon;
            Text = $"Scan result - {student.Name} - {examTitle}";
            StartPosition = FormStartPosition.CenterParent;
            Size = new Size(UiHelper.Px(this, 1020), UiHelper.Px(this, 720));
            MinimumSize = new Size(UiHelper.Px(this, 760), UiHelper.Px(this, 520));
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            // graded image
            var pic = new PictureBox
            {
                Dock = DockStyle.Fill,
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            if (result.GradedPng != null)
            {
                using var ms = new MemoryStream(result.GradedPng);
                using var tmp = new Bitmap(ms);
                pic.Image = new Bitmap(tmp);
            }
            FormClosed += (s, e) => pic.Image?.Dispose();

            // notes
            string notes = ScanReport.Describe(fileName, result, null);
            if (pageCount > 1)
                notes += Environment.NewLine + Environment.NewLine +
                         $"Note: this PDF has {pageCount} pages. Only page 1 was scanned for {student.Name}.";
            var txtNotes = new TextBox
            {
                Dock = DockStyle.Fill,
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.White,
                Text = notes
            };
            var right = new Panel { Dock = DockStyle.Right, Width = UiHelper.Px(this, 380), Padding = new Padding(12, 0, 0, 0) };
            right.Controls.Add(txtNotes);

            // buttons
            var btnApply = new Button();
            var btnSave = new Button();
            var btnDiscard = new Button();
            UiHelper.StyleButton(btnApply, $"Save & use {result.Correct}/{result.Total} as grade", primary: true);
            UiHelper.StyleButton(btnSave, "Save only");
            UiHelper.StyleButton(btnDiscard, "Discard");

            btnApply.Click += (s, e) => { Choice = ScanChoice.SaveAndApply; DialogResult = DialogResult.OK; };
            btnSave.Click += (s, e) => { Choice = ScanChoice.SaveOnly; DialogResult = DialogResult.OK; };
            btnDiscard.Click += (s, e) => { Choice = ScanChoice.Discard; DialogResult = DialogResult.Cancel; };

            var note = new Label
            {
                AutoSize = true,
                Margin = new Padding(12, 8, 0, 0),
                ForeColor = Color.FromArgb(95, 99, 104),
                Text = existingGrade.HasValue && Math.Abs(existingGrade.Value - result.Correct) > 0.0001
                    ? $"The current grade is {GradeMath.Fmt(existingGrade.Value)}. \"Save & use\" will replace it."
                    : (result.Flagged > 0 ? "Some items need review - check them on the paper before using this score." : "")
            };
            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(12, 10, 12, 10)
            };
            bar.Controls.AddRange(new Control[] { btnApply, btnSave, btnDiscard, note });

            // first added = laid out last (Fill); edge-docked panels after it
            Controls.Add(pic);
            Controls.Add(right);
            Controls.Add(bar);
        }
    }
}
