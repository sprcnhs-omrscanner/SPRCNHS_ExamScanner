using System.Text;
using OMR_Form.Services;

namespace OMR_Form
{
    public class ScanForm : Form
    {
        private sealed record ScanDetail(byte[]? Png, string Text);

        private readonly OmrScanner scanner = new();
        private readonly ComboBox cmbExam = new();
        private readonly TextBox txtName = new();
        private readonly TextBox txtLrn = new();
        private readonly Button btnSingle = new();
        private readonly Button btnFolder = new();
        private readonly ProgressBar progress = new();
        private readonly ListView lvResults = new();
        private readonly TextBox txtDetails = new();
        private readonly PictureBox picGraded = new();
        private readonly Label lblStatus = new();

        private static readonly string[] ImageExts = { ".jpg", ".jpeg", ".png", ".tif", ".tiff", ".bmp", ".pdf" };

        public ScanForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = $"School OMR - Scan & Check ({AppSession.ActiveTermName})";
            Size = new Size(UiHelper.Px(this, 1300), UiHelper.Px(this, 780));
            UiHelper.FitToScreen(this);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);

            var termBanner = UiHelper.TermDivider(
                $"Active term: {AppSession.ActiveTermName}",
                "Showing scanned exams for this term",
                Color.FromArgb(0, 200, 80));
            termBanner.Dock = DockStyle.Top;

            cmbExam.DropDownStyle = ComboBoxStyle.DropDownList;
            UiHelper.StyleButton(btnSingle, "Scan Single Sheet", primary: true);
            btnSingle.Click += BtnSingle_Click;
            UiHelper.StyleButton(btnFolder, "Scan Folder");
            btnFolder.Click += BtnFolder_Click;
            progress.Width = UiHelper.Px(this, 320);
            progress.Height = UiHelper.Px(this, 22);
            progress.Margin = new Padding(6, 8, 0, 0);

            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16, 12, 16, 8)
            };
            top.Controls.Add(UiHelper.Row(
                UiHelper.Field("Exam", cmbExam, UiHelper.Px(this, 300)),
                UiHelper.Field("Student name (single mode)", txtName, UiHelper.Px(this, 240)),
                UiHelper.Field("LRN (single mode)", txtLrn, UiHelper.Px(this, 180))));
            var buttons = UiHelper.Row(btnSingle, btnFolder, progress);
            buttons.Margin = new Padding(0, 8, 0, 0);
            top.Controls.Add(buttons);

            lblStatus.Dock = DockStyle.Bottom;
            lblStatus.AutoSize = true;
            lblStatus.Padding = new Padding(16, 6, 0, 6);
            lblStatus.Text = "Ready";

            var leftPanel = new Panel { Dock = DockStyle.Left, Width = UiHelper.Px(this, 720) };

            lvResults.Dock = DockStyle.Fill;
            lvResults.View = View.Details;
            lvResults.FullRowSelect = true;
            lvResults.HideSelection = false;
            lvResults.MultiSelect = false;
            lvResults.Columns.Add("File", UiHelper.Px(this, 220));
            lvResults.Columns.Add("Status", UiHelper.Px(this, 120));
            lvResults.Columns.Add("Score", UiHelper.Px(this, 80));
            lvResults.Columns.Add("Notes", UiHelper.Px(this, 260));
            lvResults.SelectedIndexChanged += (s, e) => ShowSelected();
            lvResults.DoubleClick += (s, e) =>
            {
                if (lvResults.SelectedItems.Count > 0 && lvResults.SelectedItems[0].Tag is ScanDetail d)
                    MessageBox.Show(d.Text, lvResults.SelectedItems[0].Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
            };

            txtDetails.Dock = DockStyle.Bottom;
            txtDetails.Height = UiHelper.Px(this, 220);
            txtDetails.Multiline = true;
            txtDetails.ReadOnly = true;
            txtDetails.ScrollBars = ScrollBars.Vertical;
            txtDetails.BackColor = Color.White;
            txtDetails.Text = "Click a row above to see its full notes here.";

            leftPanel.Controls.Add(lvResults);
            leftPanel.Controls.Add(txtDetails);

            picGraded.Dock = DockStyle.Fill;
            picGraded.SizeMode = PictureBoxSizeMode.Zoom;
            picGraded.BackColor = Color.White;
            picGraded.BorderStyle = BorderStyle.FixedSingle;

            Controls.Add(picGraded);
            Controls.Add(leftPanel);
            Controls.Add(lblStatus);
            Controls.Add(top);
            Controls.Add(termBanner);

            FormClosed += (s, e) => picGraded.Image?.Dispose();
            LoadExams();
        }

        private void LoadExams()
        {
            cmbExam.Items.Clear();
            foreach (var ex in DatabaseHelper.GetExamsByTerm(AppSession.ActiveTermId, includeManual: false))
                cmbExam.Items.Add(ex);
            if (cmbExam.Items.Count > 0) cmbExam.SelectedIndex = 0;
        }

        private void ShowSelected()
        {
            if (lvResults.SelectedItems.Count == 0) return;
            if (lvResults.SelectedItems[0].Tag is not ScanDetail d) return;

            txtDetails.Text = d.Text;
            if (d.Png != null) ShowGraded(d.Png);
        }

        private async void BtnSingle_Click(object? sender, EventArgs e)
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Select a scanned answer sheet",
                Filter = "Scans (images or PDF)|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp;*.pdf|All files|*.*"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;
            await ScanFilesAsync(new[] { dlg.FileName }, batch: false);
        }

        private async void BtnFolder_Click(object? sender, EventArgs e)
        {
            using var dlg = new FolderBrowserDialog { Description = "Select the folder of scanned sheets" };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            var files = Directory.GetFiles(dlg.SelectedPath)
                .Where(f => ImageExts.Contains(Path.GetExtension(f).ToLowerInvariant()))
                .OrderBy(f => f)
                .ToList();

            if (files.Count == 0)
            {
                MessageBox.Show("No image or PDF files found in that folder.");
                return;
            }
            await ScanFilesAsync(files, batch: true);
        }

        private async Task ScanFilesAsync(IReadOnlyList<string> files, bool batch)
        {
            if (cmbExam.SelectedItem is not ExamInfo exam)
            {
                MessageBox.Show($"Create an exam for {AppSession.ActiveTermName} in Answer Key & Sheet Generator and select it first.");
                return;
            }

            string[] key = DatabaseHelper.GetAnswerKey(exam.Id);
            if (key.Length == 0)
            {
                MessageBox.Show("That exam has no answer key.");
                return;
            }

            btnSingle.Enabled = btnFolder.Enabled = false;
            progress.Minimum = 0;
            progress.Maximum = files.Count;
            progress.Value = 0;

            int ok = 0, failed = 0;
            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                string baseName = Path.GetFileNameWithoutExtension(file);
                bool isPdf = Path.GetExtension(file).Equals(".pdf", StringComparison.OrdinalIgnoreCase);

                var sheets = new List<(string Label, string Id, string Source, byte[] Bytes)>();
                lblStatus.Text = $"Reading {fileName} ...";
                try
                {
                    if (isPdf)
                    {
                        List<byte[]> pages = await Task.Run(() => PdfRasterizer.RenderPagesAsync(file));
                        for (int p = 0; p < pages.Count; p++)
                        {
                            bool multi = pages.Count > 1;
                            sheets.Add((
                                multi ? $"{fileName} (page {p + 1})" : fileName,
                                multi ? $"{baseName}_p{p + 1}" : baseName,
                                multi ? $"{file} (page {p + 1})" : file,
                                pages[p]));
                        }
                        if (pages.Count > 1) progress.Maximum += pages.Count - 1;
                    }
                    else
                    {
                        byte[] bytes = await Task.Run(() => File.ReadAllBytes(file));
                        sheets.Add((fileName, baseName, file, bytes));
                    }
                }
                catch (Exception ex)
                {
                    string why = "Could not open this file: " + ex.Message + Environment.NewLine + Environment.NewLine +
                                 "What to do: make sure the file is not open in another program, is not password-protected, " +
                                 "and is a normal image or PDF.";
                    var bad = new ListViewItem(new[] { fileName, "Failed", "", "Could not open file" })
                    {
                        Tag = new ScanDetail(null, ScanReport.Describe(fileName, null, why))
                    };
                    lvResults.Items.Add(bad);
                    bad.Selected = true;
                    failed++;
                    progress.Value = Math.Min(progress.Maximum, progress.Value + 1);
                    continue;
                }

                foreach (var sheet in sheets)
                {
                    var item = new ListViewItem(new[] { sheet.Label, "Processing...", "", "" })
                    {
                        Tag = new ScanDetail(null, "Processing " + sheet.Label + " ...")
                    };
                    lvResults.Items.Add(item);
                    item.EnsureVisible();
                    lblStatus.Text = $"Processing {sheet.Label} ...";

                    OmrResult result = await Task.Run(() => scanner.ProcessBytes(sheet.Bytes, key));

                    if (result.Ok)
                    {
                        bool useTyped = !batch && sheets.Count == 1;
                        string lrn = useTyped && txtLrn.Text.Trim().Length > 0 ? txtLrn.Text.Trim() : sheet.Id;
                        string name = useTyped ? txtName.Text.Trim() : "";

                        try { DatabaseHelper.SaveResult(exam.Id, lrn, name, sheet.Source, result); }
                        catch (Exception ex) { MessageBox.Show("Could not save result:\n" + ex.Message); }

                        item.SubItems[1].Text = result.Flagged > 0 ? "Needs review" : "Success";
                        item.SubItems[2].Text = $"{result.Correct}/{result.Total}";
                        item.SubItems[3].Text = $"{result.Blank} blank, {result.Flagged} flagged";
                        item.Tag = new ScanDetail(result.GradedPng, ScanReport.Describe(sheet.Label, result, null));
                        ok++;
                    }
                    else
                    {
                        item.SubItems[1].Text = "Failed";
                        item.SubItems[3].Text = result.Error;
                        item.Tag = new ScanDetail(null, ScanReport.Describe(sheet.Label, null, result.Error));
                        failed++;
                    }

                    item.Selected = true;
                    progress.Value = Math.Min(progress.Maximum, progress.Value + 1);
                }
            }

            lblStatus.Text = $"Done. {ok} scanned, {failed} failed. Results saved - see the Results module.";
            btnSingle.Enabled = btnFolder.Enabled = true;
        }

        private void ShowGraded(byte[] png)
        {
            using var ms = new MemoryStream(png);
            using var tmp = new Bitmap(ms);
            var copy = new Bitmap(tmp);
            var old = picGraded.Image;
            picGraded.Image = copy;
            old?.Dispose();
        }
    }
}
