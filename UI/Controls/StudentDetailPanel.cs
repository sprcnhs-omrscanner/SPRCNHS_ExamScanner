using System.Globalization;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class StudentDetailPanel : SmoothUserControl
    {
        private const string AllTerms = "All terms";

        private readonly StudentFieldsControl fields = new();
        private readonly Label lblTitle = new();
        private readonly Label lblSaved = new();
        private readonly Label lblGradeMsg = new();
        private readonly Button btnSave = new();
        private readonly Button btnDelete = new();
        private readonly ComboBox cmbTerm = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly DataGridView grid = new();
        private readonly CheckBox chkAuto = new();

        private readonly DataGridViewTextBoxColumn colExam = new();
        private readonly DataGridViewTextBoxColumn colScanned = new();
        private readonly DataGridViewTextBoxColumn colGrade = new();
        private readonly DataGridViewTextBoxColumn colPct = new();
        private readonly DataGridViewTextBoxColumn colBy = new();
        private readonly DataGridViewButtonColumn colScan = new();
        private readonly DataGridViewButtonColumn colUse = new();

        private readonly Label lblScheme = new();
        private readonly DataGridView gridComputed = new();
        private readonly Label lblComputed = new();

        private Student? current;
        private bool loading;
        private bool busy;

        public event Action? ProfileSaved;
        public event Action? Deleted;

        public StudentDetailPanel()
        {
            BackColor = Color.White;
            Dock = DockStyle.Fill;

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(20, 18, 20, 18)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            lblTitle.AutoSize = true;
            lblTitle.Font = new Font("Segoe UI", 15f, FontStyle.Bold);
            lblTitle.Margin = new Padding(0, 0, 0, 2);
            UiHelper.AddRow(table, lblTitle);

            UiHelper.AddRow(table, new Label
            {
                Text = "Profile - change anything, then press Save changes.",
                AutoSize = true,
                ForeColor = Color.FromArgb(95, 99, 104)
            });

            UiHelper.AddRow(table, fields);

            UiHelper.StyleButton(btnSave, "Save changes", primary: true);
            btnSave.Click += (s, e) => SaveProfile();
            UiHelper.StyleButton(btnDelete, "Delete student");
            btnDelete.ForeColor = Color.FromArgb(197, 34, 31);
            btnDelete.Click += (s, e) => DeleteCurrent();
            lblSaved.AutoSize = true;
            lblSaved.ForeColor = Color.FromArgb(24, 128, 56);
            lblSaved.Margin = new Padding(6, 8, 0, 0);
            var buttons = UiHelper.Row(btnSave, btnDelete, lblSaved);
            buttons.Margin = new Padding(0, 12, 0, 0);
            UiHelper.AddRow(table, buttons);

            fields.SubmitRequested += SaveProfile;

            UiHelper.AddRow(table, new Label
            {
                Text = "Grades",
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Margin = new Padding(0, 24, 0, 2)
            });

            cmbTerm.SelectedIndexChanged += (s, e) =>
            {
                if (loading) return;
                if (cmbTerm.SelectedItem is TermInfo selectedTerm)
                    StudentsForm.PersistSelectedTerm(selectedTerm);
                LoadGrades();
            };
            var termRow = UiHelper.Row(UiHelper.Field("Term", cmbTerm, UiHelper.Px(this, 180)));
            termRow.Margin = new Padding(0, 4, 0, 6);
            UiHelper.AddRow(table, termRow);

            UiHelper.AddRow(table, new Label
            {
                Text = "Type the grade (score) for each assessment - you can change it any time. " +
                       "\"Scan...\" scans this student's sheet; \"Use scan\" copies the scanned score into the grade.",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 50),
                ForeColor = Color.FromArgb(95, 99, 104)
            });

            ConfigureGrid();
            grid.Dock = DockStyle.Fill;
            grid.Height = UiHelper.Px(this, 250);
            UiHelper.AddRow(table, grid);

            lblGradeMsg.AutoSize = true;
            lblGradeMsg.Margin = new Padding(0, 6, 0, 0);
            UiHelper.AddRow(table, lblGradeMsg);

            UiHelper.AddRow(table, new Label
            {
                Text = "Computed grade",
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Margin = new Padding(0, 24, 0, 2)
            });

            lblScheme.AutoSize = true;
            lblScheme.ForeColor = Color.FromArgb(95, 99, 104);
            lblScheme.Margin = new Padding(0, 0, 0, 6);
            UiHelper.AddRow(table, lblScheme);

            ConfigureComputedGrid();
            gridComputed.Dock = DockStyle.Fill;
            UiHelper.AddRow(table, gridComputed);

            lblComputed.AutoSize = false;
            lblComputed.Dock = DockStyle.Fill;
            lblComputed.Height = UiHelper.Px(this, 110);
            lblComputed.Margin = new Padding(0, 8, 0, 0);
            UiHelper.AddRow(table, lblComputed);

            chkAuto.Text = "Auto-apply scanned scores (off by default)";
            chkAuto.AutoSize = true;
            chkAuto.Margin = new Padding(0, 14, 0, 0);
            chkAuto.CheckedChanged += (s, e) =>
            {
                if (loading) return;
                DatabaseHelper.SetSetting(DatabaseHelper.SettingAutoApply, chkAuto.Checked ? "1" : "0");
            };
            UiHelper.AddRow(table, chkAuto);

            UiHelper.AddRow(table, new Label
            {
                Text = "When ON, a newly scanned sheet fills in the grade by itself if this student has no grade " +
                       "yet. Grades you typed or applied are never overwritten, and every grade stays editable.",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 66),
                ForeColor = Color.FromArgb(95, 99, 104)
            });

            Controls.Add(table);
        }

        private int? SelectedTermId => (cmbTerm.SelectedItem as TermInfo)?.Id;

        private void FillTerms()
        {
            loading = true;
            cmbTerm.Items.Clear();
            cmbTerm.Items.Add(AllTerms);
            int idx = 0;
            foreach (var t in DatabaseHelper.GetTerms())
            {
                int i = cmbTerm.Items.Add(t);
                if (t.Id == AppSession.ActiveTermId) idx = i;
            }
            cmbTerm.SelectedIndex = idx;
            loading = false;
        }

        private void ConfigureGrid()
        {
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.AllowUserToResizeRows = false;
            grid.RowHeadersVisible = false;
            grid.BackgroundColor = Color.White;
            grid.BorderStyle = BorderStyle.FixedSingle;
            grid.EditMode = DataGridViewEditMode.EditOnEnter;
            grid.SelectionMode = DataGridViewSelectionMode.CellSelect;
            grid.MultiSelect = false;
            grid.RowTemplate.Height = UiHelper.Px(this, 30);
            grid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            colExam.HeaderText = "Assessment";
            colExam.ReadOnly = true;
            colExam.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            colExam.MinimumWidth = UiHelper.Px(this, 110);

            colScanned.HeaderText = "Scanned";
            colScanned.ReadOnly = true;
            colScanned.Width = UiHelper.Px(this, 74);

            colGrade.HeaderText = "Grade";
            colGrade.Width = UiHelper.Px(this, 62);

            colPct.HeaderText = "%";
            colPct.ReadOnly = true;
            colPct.Width = UiHelper.Px(this, 56);

            colBy.HeaderText = "By";
            colBy.ReadOnly = true;
            colBy.Width = UiHelper.Px(this, 64);

            colScan.HeaderText = "";
            colScan.Text = "Scan...";
            colScan.UseColumnTextForButtonValue = true;
            colScan.FlatStyle = FlatStyle.Flat;
            colScan.Width = UiHelper.Px(this, 76);

            colUse.HeaderText = "";
            colUse.Text = "Use scan";
            colUse.UseColumnTextForButtonValue = true;
            colUse.FlatStyle = FlatStyle.Flat;
            colUse.Width = UiHelper.Px(this, 84);

            var cols = new DataGridViewColumn[] { colExam, colScanned, colGrade, colPct, colBy, colScan, colUse };
            foreach (var c in cols) c.SortMode = DataGridViewColumnSortMode.NotSortable;
            grid.Columns.AddRange(cols);

            grid.CellEndEdit += Grid_CellEndEdit;
            grid.CellContentClick += Grid_CellContentClick;
        }

        private void ConfigureComputedGrid()
        {
            gridComputed.AllowUserToAddRows = false;
            gridComputed.AllowUserToDeleteRows = false;
            gridComputed.AllowUserToResizeRows = false;
            gridComputed.AllowUserToResizeColumns = false;
            gridComputed.RowHeadersVisible = false;
            gridComputed.ReadOnly = true;
            gridComputed.BackgroundColor = Color.White;
            gridComputed.BorderStyle = BorderStyle.FixedSingle;
            gridComputed.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridComputed.ScrollBars = ScrollBars.None;
            gridComputed.RowTemplate.Height = UiHelper.Px(this, 28);
            gridComputed.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            gridComputed.ColumnHeadersHeight = UiHelper.Px(this, 28);
            gridComputed.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            gridComputed.Columns.Add("c1", "Component");
            gridComputed.Columns.Add("c2", "Weight");
            gridComputed.Columns.Add("c3", "Your score");
            gridComputed.Columns.Add("c4", "Graded");
            gridComputed.Columns[0].FillWeight = 190;
            gridComputed.Columns[1].FillWeight = 60;
            gridComputed.Columns[2].FillWeight = 80;
            gridComputed.Columns[3].FillWeight = 60;
            foreach (DataGridViewColumn c in gridComputed.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
        }

        public void ShowStudent(Student s, IEnumerable<string> sections)
        {
            current = s;
            fields.SetSections(sections);
            fields.Load(s);
            lblTitle.Text = s.Name;
            lblSaved.Text = "";
            lblGradeMsg.Text = "";

            FillTerms();

            loading = true;
            chkAuto.Checked = DatabaseHelper.GetSetting(DatabaseHelper.SettingAutoApply, "0") == "1";
            loading = false;

            LoadGrades();
            AutoScrollPosition = new Point(0, 0);
        }

        private void LoadGrades()
        {
            if (current == null) return;
            loading = true;
            grid.Rows.Clear();

            bool showTermPrefix = SelectedTermId == null;
            var rows = DatabaseHelper.GetStudentGradesByTerm(current.Id, current.Lrn, SelectedTermId);
            foreach (var g in rows)
            {
                string title = showTermPrefix ? $"[{g.TermName}] {g.ExamTitle}" : g.ExamTitle;
                int i = grid.Rows.Add(
                    title + " (" + g.ItemCount + (g.IsManual ? " pts" : "") + ")",
                    g.ScannedScore.HasValue ? $"{Fmt(g.ScannedScore.Value)}/{g.ItemCount}" : "\u2014",
                    g.Grade.HasValue ? Fmt(g.Grade.Value) : "",
                    g.Grade.HasValue ? Pct(g.Grade.Value, g.ItemCount) : "",
                    SourceText(g.Source),
                    "", "");
                var row = grid.Rows[i];
                row.Tag = g;
                row.Cells[colExam.Index].ToolTipText = g.Component.Length > 0
                    ? "Counts toward: " + g.Component
                    : "Not assigned to a grading component yet (Settings > Assessments).";

                if (g.IsManual)
                {
                    row.Cells[colScan.Index] = new DataGridViewTextBoxCell { Value = "" };
                    row.Cells[colUse.Index] = new DataGridViewTextBoxCell { Value = "" };
                }
            }
            loading = false;

            if (rows.Count == 0)
                ShowGradeMessage("No assessments for this term yet. Create an exam in Answer Key & Sheet Generator, or add one in Settings.", error: false);
            else if (current.Lrn.Length == 0)
                ShowGradeMessage("No LRN yet - scans done here still count for this student. Add the LRN so scans from Scan & Check are matched too.", error: false);

            RefreshComputed();
        }

        private void RefreshComputed()
        {
            if (current == null) return;

            GradingScheme scheme = DatabaseHelper.GetScheme(AppSession.TeacherEmail, current.GradeLevel, current.Section);
            GradeSummary sum = GradeCalculator.Compute(current, scheme, DatabaseHelper.GetRecordedScoresByTerm(SelectedTermId));

            string termText = cmbTerm.SelectedItem is TermInfo t ? t.ToString() : AllTerms;
            string cls = (current.GradeLevel + (current.Section.Length > 0 ? " - " + current.Section : "")).Trim();
            lblScheme.Text = scheme.Origin switch
            {
                "class" => $"{termText} · Using the weights set for {cls}.",
                "default" => $"{termText} · Using your default weights.",
                _ => $"{termText} · Using the built-in weights (change them in Settings)."
            };

            gridComputed.Rows.Clear();
            foreach (var c in sum.Components)
                gridComputed.Rows.Add(c.Name, GradeMath.Fmt(c.Weight, 1) + "%",
                    c.Percent.HasValue ? GradeMath.Fmt(c.Percent.Value, 1) + "%" : "\u2014", c.Assessments.ToString());
            gridComputed.Height = gridComputed.ColumnHeadersHeight +
                                  Math.Max(1, sum.Components.Count) * gridComputed.RowTemplate.Height + 2;

            if (!sum.Initial.HasValue)
            {
                lblComputed.ForeColor = Color.FromArgb(95, 99, 104);
                lblComputed.Text = "No grades recorded yet. The computed grade appears as soon as you record some " +
                                   "(and they are assigned to a component).";
                if (sum.UncountedAssessments > 0)
                    lblComputed.Text += Environment.NewLine + $"{sum.UncountedAssessments} graded assessment(s) are not assigned to a component of this scheme (Settings > Assessments).";
                return;
            }

            var lines = new List<string>();
            string headline = "Current grade: " + GradeMath.Fmt(sum.Initial.Value, 2);
            double shown = sum.Final ?? sum.Initial.Value;
            if (scheme.Transmute && sum.Transmuted.HasValue)
                headline += $"  \u2192  transmuted {sum.Transmuted}";
            headline += $"  ({GradeMath.Descriptor(shown)})";
            headline += sum.Passed == true ? "  \u2013  Passed" : "  \u2013  Below the passing mark of " + GradeMath.Fmt(scheme.PassingMark, 1);
            lines.Add(headline);

            if (!sum.Complete)
            {
                var missing = sum.Components.Where(c => !c.Percent.HasValue).Select(c => c.Name);
                lines.Add("Not counted yet (no grades): " + string.Join(", ", missing) + ".");
                if (sum.InitialIfMissingAsZero.HasValue)
                    lines.Add("If those count as zero, the grade would be " + GradeMath.Fmt(sum.InitialIfMissingAsZero.Value, 2) + ".");
            }
            if (sum.UncountedAssessments > 0)
                lines.Add($"{sum.UncountedAssessments} graded assessment(s) are not assigned to a component of this scheme (Settings > Assessments).");

            lblComputed.ForeColor = sum.Passed == true ? Color.FromArgb(24, 128, 56) : Color.FromArgb(197, 34, 31);
            lblComputed.Text = string.Join(Environment.NewLine, lines);
        }

        private void SaveProfile()
        {
            if (current == null) return;
            Student? updated = fields.Read(current.Id);
            if (updated == null) return;

            try
            {
                DatabaseHelper.UpdateStudent(updated);
            }
            catch (Exception ex)
            {
                fields.ShowError("Could not save:" + Environment.NewLine + ex.Message);
                return;
            }

            current = updated;
            lblTitle.Text = updated.Name;
            lblSaved.Text = "\u2713 Profile saved";
            LoadGrades();
            ProfileSaved?.Invoke();
        }

        private void DeleteCurrent()
        {
            if (current == null) return;
            if (!ConfirmDelete(this, current)) return;

            DatabaseHelper.DeleteStudent(current.Id);
            current = null;
            Deleted?.Invoke();
        }

        public static bool ConfirmDelete(IWin32Window owner, Student s) =>
            MessageBox.Show(owner,
                $"Delete {s.Name}?" + Environment.NewLine + Environment.NewLine +
                "Their recorded grades will be deleted too. Scanned results stay in the Results module.",
                "Delete student", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

        private void Grid_CellEndEdit(object? sender, DataGridViewCellEventArgs e)
        {
            if (loading || current == null || e.RowIndex < 0 || e.ColumnIndex != colGrade.Index) return;

            DataGridViewRow row = grid.Rows[e.RowIndex];
            var g = (StudentGradeRow)row.Tag!;
            string text = Convert.ToString(row.Cells[colGrade.Index].Value)?.Trim() ?? "";

            if (text.Length == 0)
            {
                DatabaseHelper.ClearStudentGrade(current.Id, g.ExamId);
                ApplyToRow(row, g with { Grade = null, Source = "" });
                ShowGradeMessage($"Grade for {g.ExamTitle} removed.", error: false);
                RefreshComputed();
                return;
            }

            if (!double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double value)
                || value < 0 || value > g.ItemCount)
            {
                ApplyToRow(row, g);
                ShowGradeMessage($"A grade must be a number from 0 to {g.ItemCount}.", error: true);
                return;
            }

            DatabaseHelper.SetStudentGrade(current.Id, g.ExamId, value, "manual");
            ApplyToRow(row, g with { Grade = value, Source = "manual" });
            ShowGradeMessage($"\u2713 Saved: {g.ExamTitle} = {Fmt(value)} / {g.ItemCount}", error: false);
            RefreshComputed();
        }

        private void Grid_CellContentClick(object? sender, DataGridViewCellEventArgs e)
        {
            if (current == null || busy || e.RowIndex < 0) return;
            DataGridViewRow row = grid.Rows[e.RowIndex];
            if (row.Tag is not StudentGradeRow g) return;

            if (e.ColumnIndex == colScan.Index && !g.IsManual)
                _ = ScanForRowAsync(g);
            else if (e.ColumnIndex == colUse.Index && !g.IsManual)
                UseScanned(row, g);
        }

        private void UseScanned(DataGridViewRow row, StudentGradeRow g)
        {
            if (current == null) return;

            if (!g.ScannedScore.HasValue)
            {
                ShowGradeMessage($"No scanned sheet yet for {current.Name} on \"{g.ExamTitle}\". Press Scan... to scan one.", error: true);
                return;
            }

            double scanned = g.ScannedScore.Value;
            if (g.Grade.HasValue && Math.Abs(g.Grade.Value - scanned) > 0.0001)
            {
                var answer = MessageBox.Show(this,
                    $"{g.ExamTitle}: the grade is currently {Fmt(g.Grade.Value)}, the scanned score is {Fmt(scanned)}." +
                    Environment.NewLine + Environment.NewLine + "Replace the grade with the scanned score?",
                    "Use scanned score", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) return;
            }

            DatabaseHelper.SetStudentGrade(current.Id, g.ExamId, scanned, "applied");
            ApplyToRow(row, g with { Grade = scanned, Source = "applied" });
            ShowGradeMessage($"\u2713 Applied: {g.ExamTitle} = {Fmt(scanned)} / {g.ItemCount}", error: false);
            RefreshComputed();
        }

        private async Task ScanForRowAsync(StudentGradeRow g)
        {
            if (current == null || busy) return;
            Student student = current;

            string[] key = DatabaseHelper.GetAnswerKey(g.ExamId);
            if (key.Length == 0)
            {
                ShowGradeMessage("This assessment has no answer key, so it can't be scanned. Type the grade instead.", error: true);
                return;
            }

            using var dlg = new OpenFileDialog
            {
                Title = $"Scan a sheet for {student.Name} - {g.ExamTitle}",
                Filter = "Scans (images or PDF)|*.jpg;*.jpeg;*.png;*.tif;*.tiff;*.bmp;*.pdf|All files|*.*"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            busy = true;
            grid.Enabled = false;
            ShowGradeMessage("Scanning... please wait.", error: false);

            StudentScanService.Outcome outcome;
            try
            {
                outcome = await StudentScanService.ScanFirstSheetAsync(dlg.FileName, key);
            }
            catch (Exception ex)
            {
                busy = false;
                grid.Enabled = true;
                ShowGradeMessage("Could not open that file: " + ex.Message, error: true);
                return;
            }
            busy = false;
            grid.Enabled = true;

            OmrResult result = outcome.Result;
            string fileName = Path.GetFileName(dlg.FileName);

            if (!result.Ok)
            {
                ShowGradeMessage("The scan failed - see the message.", error: true);
                MessageBox.Show(this, ScanReport.Describe(fileName, null, result.Error), "Scan failed",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            using var review = new ScanResultDialog(student, g.ExamTitle, result, outcome.PageCount, fileName, g.Grade);
            review.ShowDialog(FindForm());

            if (review.Choice == ScanChoice.Discard)
            {
                ShowGradeMessage("Scan discarded - nothing was saved.", error: false);
                return;
            }

            try
            {
                DatabaseHelper.SaveResult(g.ExamId, student.Lrn, student.Name, dlg.FileName, result, student.Id);
                if (review.Choice == ScanChoice.SaveAndApply)
                {
                    DatabaseHelper.SetStudentGrade(student.Id, g.ExamId, result.Correct, "applied");
                    ShowGradeMessage($"\u2713 Saved and applied: {g.ExamTitle} = {result.Correct} / {result.Total}", error: false);
                }
                else
                {
                    ShowGradeMessage($"\u2713 Scan saved ({result.Correct}/{result.Total}). Press Use scan when you want it as the grade.", error: false);
                }
            }
            catch (Exception ex)
            {
                ShowGradeMessage("Could not save the scan: " + ex.Message, error: true);
                return;
            }

            LoadGrades();
        }

        private void ApplyToRow(DataGridViewRow row, StudentGradeRow g)
        {
            loading = true;
            row.Tag = g;
            row.Cells[colGrade.Index].Value = g.Grade.HasValue ? Fmt(g.Grade.Value) : "";
            row.Cells[colPct.Index].Value = g.Grade.HasValue ? Pct(g.Grade.Value, g.ItemCount) : "";
            row.Cells[colBy.Index].Value = SourceText(g.Source);
            loading = false;
        }

        private void ShowGradeMessage(string text, bool error)
        {
            lblGradeMsg.ForeColor = error ? Color.FromArgb(197, 34, 31) : Color.FromArgb(24, 128, 56);
            lblGradeMsg.Text = text;
        }

        private static string Fmt(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static string Pct(double score, int total) =>
            total > 0 ? (100.0 * score / total).ToString("0.#", CultureInfo.InvariantCulture) + "%" : "";

        private static string SourceText(string source) => source switch
        {
            "manual" => "Typed",
            "applied" => "Applied",
            "scan" => "Auto",
            _ => ""
        };
    }
}
