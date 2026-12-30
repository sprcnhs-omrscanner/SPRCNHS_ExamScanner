using System.Diagnostics;
using System.Text.RegularExpressions;
using OMR_Form.Services;

namespace OMR_Form
{
    public class AnswerKeyForm : Form
    {
        private readonly ComboBox cmbTitle = new()
        {
            DropDownStyle = ComboBoxStyle.DropDown,
            AutoCompleteMode = AutoCompleteMode.SuggestAppend,
            AutoCompleteSource = AutoCompleteSource.ListItems
        };
        private readonly NumericUpDown numCount = new();
        private readonly ComboBox cmbComponent = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button btnBuild = new();
        private readonly Button btnSave = new();
        private readonly Button btnPrint = new();
        private readonly FlowLayoutPanel rowsPanel = new SmoothFlowPanel();
        private readonly List<RadioButton[]> rows = new();
        private static readonly string[] Choices = { "A", "B", "C", "D" };

        private ExamInfo? _selectedExam;

        public AnswerKeyForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = $"School OMR - Answer Key & Sheet Generator ({AppSession.ActiveTermName})";
            Size = new Size(UiHelper.Px(this, 640), UiHelper.Px(this, 720));
            MinimumSize = new Size(UiHelper.Px(this, 520), UiHelper.Px(this, 400));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            RefreshTitleList();
            cmbTitle.Text = "Quiz 1";

            cmbTitle.SelectedIndexChanged += (s, e) =>
            {
                _selectedExam = cmbTitle.SelectedItem as ExamInfo;
                if (_selectedExam == null) return;

                cmbTitle.Text = _selectedExam.Title;

                int count = Math.Clamp(_selectedExam.ItemCount, (int)numCount.Minimum, (int)numCount.Maximum);
                numCount.Value = count;

                if (!string.IsNullOrWhiteSpace(_selectedExam.Component))
                {
                    int idx = cmbComponent.FindStringExact(_selectedExam.Component);
                    if (idx < 0)
                    {
                        cmbComponent.Items.Add(_selectedExam.Component);
                        idx = cmbComponent.Items.Count - 1;
                    }
                    cmbComponent.SelectedIndex = idx;
                }
                else
                {
                    cmbComponent.SelectedIndex = 0;
                }

                BuildRows(count);
            };

            cmbTitle.TextChanged += (s, e) =>
            {
                if (_selectedExam != null && !string.Equals(cmbTitle.Text.Trim(), _selectedExam.Title, StringComparison.OrdinalIgnoreCase))
                    _selectedExam = null;
            };

            numCount.Minimum = 1;
            numCount.Maximum = SheetGenerator.MaxQuestions;
            numCount.Value = 20;

            cmbComponent.Items.Add("(not assigned yet)");
            foreach (string name in DatabaseHelper.GetComponentNames(AppSession.TeacherEmail))
                cmbComponent.Items.Add(name);
            cmbComponent.SelectedIndex = cmbComponent.Items.Count > 1 ? 1 : 0;

            UiHelper.StyleButton(btnBuild, "Build Key Rows");
            btnBuild.Click += (s, e) => BuildRows((int)numCount.Value);
            UiHelper.StyleButton(btnSave, "Save Exam & Key", primary: true);
            btnSave.Click += BtnSave_Click;
            UiHelper.StyleButton(btnPrint, "Print Answer Sheet (PDF)");
            btnPrint.Click += BtnPrint_Click;

            var termBanner = UiHelper.TermDivider(
                $"Active term: {AppSession.ActiveTermName}",
                "New exams saved here belong to this term",
                Color.FromArgb(59, 130, 246));
            termBanner.Dock = DockStyle.Top;

            var header = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(16, 12, 16, 8)
            };
            header.Controls.Add(UiHelper.Row(
                UiHelper.Field("Exam title", cmbTitle, UiHelper.Px(this, 360)),
                UiHelper.Field("Items (1-60)", numCount, UiHelper.Px(this, 90)),
                UiHelper.Field("Counts toward", cmbComponent, UiHelper.Px(this, 230))));
            var buttons = UiHelper.Row(btnBuild, btnSave, btnPrint);
            buttons.Margin = new Padding(0, 8, 0, 0);
            header.Controls.Add(buttons);

            rowsPanel.Dock = DockStyle.Fill;
            rowsPanel.FlowDirection = FlowDirection.TopDown;
            rowsPanel.WrapContents = false;
            rowsPanel.AutoScroll = true;
            rowsPanel.Padding = new Padding(16, 8, 0, 0);

            Controls.Add(rowsPanel);
            Controls.Add(header);
            Controls.Add(termBanner);

            BuildRows((int)numCount.Value);
        }

        private static string CleanTitle(string raw) =>
            Regex.Replace(raw.Trim(), @"\s*\(\d+\s*pts,\s*manual\)\s*$", "", RegexOptions.IgnoreCase).Trim();

        private void RefreshTitleList()
        {
            string keep = cmbTitle.Text;
            cmbTitle.Items.Clear();
            foreach (var ex in DatabaseHelper.GetExamsByTerm(AppSession.ActiveTermId, includeManual: true))
                cmbTitle.Items.Add(ex);
            cmbTitle.Text = keep;
        }

        private void BuildRows(int count)
        {
            rowsPanel.SuspendLayout();
            rowsPanel.Controls.Clear();
            rows.Clear();

            for (int i = 1; i <= count; i++)
            {
                var row = new FlowLayoutPanel
                {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Margin = new Padding(0, 0, 0, 2)
                };
                row.Controls.Add(new Label
                {
                    Text = $"{i}.",
                    AutoSize = false,
                    Width = UiHelper.Px(this, 44),
                    Height = UiHelper.Px(this, 28),
                    TextAlign = ContentAlignment.MiddleRight,
                    Margin = new Padding(0, 0, 8, 0)
                });

                var rbs = new RadioButton[4];
                for (int c = 0; c < 4; c++)
                {
                    rbs[c] = new RadioButton { Text = Choices[c], AutoSize = true, Margin = new Padding(4, 3, 14, 3) };
                    row.Controls.Add(rbs[c]);
                }
                rows.Add(rbs);
                rowsPanel.Controls.Add(row);
            }
            rowsPanel.ResumeLayout();
        }

        private void BtnSave_Click(object? sender, EventArgs e)
        {
            string title = CleanTitle(cmbTitle.Text);
            if (title.Length == 0)
            {
                MessageBox.Show("Please enter an exam title.");
                return;
            }

            var answers = new string[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                int idx = Array.FindIndex(rows[i], r => r.Checked);
                if (idx < 0)
                {
                    MessageBox.Show($"Item {i + 1} has no answer selected.");
                    return;
                }
                answers[i] = Choices[idx];
            }

            try
            {
                string component = cmbComponent.SelectedIndex > 0 ? (string)cmbComponent.SelectedItem! : "";

                ExamInfo? manualTarget = _selectedExam is { IsManual: true }
                    ? _selectedExam
                    : DatabaseHelper.GetExamsByTerm(AppSession.ActiveTermId, includeManual: true)
                        .FirstOrDefault(ex => ex.IsManual &&
                            string.Equals(CleanTitle(ex.Title), title, StringComparison.OrdinalIgnoreCase));

                if (manualTarget != null)
                {
                    DatabaseHelper.ConvertManualToExam(manualTarget.Id, title, answers, component);
                    MessageBox.Show(
                        $"Converted \"{title}\" to a scanned exam with {answers.Length} answers.\nIt will now appear in Scan & Check.",
                        "Saved");
                }
                else
                {
                    DatabaseHelper.CreateExam(title, answers, component, AppSession.ActiveTermId);
                    MessageBox.Show($"Saved \"{title}\" in {AppSession.ActiveTermName} with {answers.Length} answers.", "Saved");
                }

                _selectedExam = null;
                RefreshTitleList();
                cmbTitle.Text = title;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save:\n" + ex.Message, "Database error");
            }
        }

        private void BtnPrint_Click(object? sender, EventArgs e)
        {
            string title = CleanTitle(cmbTitle.Text);
            using var dlg = new SaveFileDialog
            {
                Filter = "PDF Files (*.pdf)|*.pdf",
                FileName = $"{title}_AnswerSheet.pdf"
            };
            if (dlg.ShowDialog() != DialogResult.OK) return;

            try
            {
                SheetGenerator.Generate(dlg.FileName, rows.Count, title);
                Process.Start(new ProcessStartInfo(dlg.FileName) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not generate the sheet:\n" + ex.Message, "Error");
            }
        }
    }
}