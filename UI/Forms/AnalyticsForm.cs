using System.Globalization;
using System.Text;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class AnalyticsForm : Form
    {
        private sealed record Measure(string Kind, int ExamId, string Name, bool IsManual)
        {
            public override string ToString() => Kind switch
            {
                "final" => "Final grade (computed)",
                "component" => "Component: " + Name,
                _ => "Assessment: " + Name
            };
        }

        private const string AllTerms = "All terms";
        private const string AllGrades = "All grade levels";
        private const string AllSections = "All sections";
        private static string Owner => AppSession.TeacherEmail;

        private readonly ComboBox cmbTerm = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbGrade = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbSection = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private bool filling;

        private readonly ComboBox cmbMeasure = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly FlowLayoutPanel tiles = new();
        private readonly BarChartPanel chart = new();
        private readonly DataGridView gridRank = new();
        private readonly Button btnItems = new();
        private readonly Button btnExportRank = new();
        private readonly Label lblNote = new();

        private readonly DataGridView gridRecord = new();
        private readonly Button btnExportRecord = new();
        private readonly Label lblRecordNote = new();

        private readonly TextBox txtNumbers = new();
        private readonly TextBox txtStatsOut = new();
        private readonly NumericUpDown numScore = new();
        private readonly NumericUpDown numTotal = new();
        private readonly Label lblPercentOut = new();

        public AnalyticsForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = "School OMR - Analytics";
            Size = new Size(UiHelper.Px(this, 1240), UiHelper.Px(this, 800));
            MinimumSize = new Size(UiHelper.Px(this, 900), UiHelper.Px(this, 600));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            var btnWeights = new Button();
            UiHelper.StyleButton(btnWeights, "Grading weights...");
            btnWeights.Click += (s, e) =>
            {
                using var f = new GradingForm();
                f.ShowDialog(this);
                FillMeasures();
                RefreshAll();
            };

            var bar = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                BackColor = Color.White,
                Padding = new Padding(20, 12, 20, 8)
            };
            bar.Controls.Add(UiHelper.Field("Term", cmbTerm, UiHelper.Px(this, 160)));
            bar.Controls.Add(UiHelper.Field("Grade level", cmbGrade, UiHelper.Px(this, 170)));
            bar.Controls.Add(UiHelper.Field("Section", cmbSection, UiHelper.Px(this, 170)));
            bar.Controls.Add(UiHelper.Field(" ", btnWeights, 0));

            cmbTerm.SelectedIndexChanged += (s, e) => { if (!filling) { FillMeasures(); RefreshAll(); } };
            cmbGrade.SelectedIndexChanged += (s, e) => { if (!filling) RefreshAll(); };
            cmbSection.SelectedIndexChanged += (s, e) => { if (!filling) RefreshAll(); };

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var t1 = new TabPage("Class analytics") { BackColor = Color.White };
            var t2 = new TabPage("Class record") { BackColor = Color.White };
            var t3 = new TabPage("Calculators") { BackColor = Color.White };
            t1.Controls.Add(BuildAnalyticsTab());
            t2.Controls.Add(BuildRecordTab());
            t3.Controls.Add(BuildCalculatorsTab());
            tabs.TabPages.AddRange(new[] { t1, t2, t3 });

            Controls.Add(tabs);
            Controls.Add(bar);

            FillFilters();
            FillMeasures();
            RefreshAll();
        }

        private int? SelectedTermId => (cmbTerm.SelectedItem as TermInfo)?.Id;

        private string SelectedTermSuffix =>
            cmbTerm.SelectedItem is TermInfo t ? "_" + t.Name.Replace(" ", "") : "_AllTerms";

        private void FillFilters()
        {
            filling = true;

            cmbTerm.Items.Clear();
            cmbTerm.Items.Add(AllTerms);
            int termIdx = 0;
            foreach (var t in DatabaseHelper.GetTerms())
            {
                int i = cmbTerm.Items.Add(t);
                if (t.Id == AppSession.ActiveTermId) termIdx = i;
            }
            cmbTerm.SelectedIndex = termIdx;

            var students = DatabaseHelper.GetStudents();

            cmbGrade.Items.Clear();
            cmbGrade.Items.Add(AllGrades);
            foreach (string g in StudentFieldsControl.GradeLevels.Where(g => students.Any(s => s.GradeLevel == g)))
                cmbGrade.Items.Add(g);
            cmbGrade.SelectedIndex = 0;

            cmbSection.Items.Clear();
            cmbSection.Items.Add(AllSections);
            foreach (string sec in students.Select(s => s.Section).Where(s => s.Length > 0)
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                cmbSection.Items.Add(sec);
            cmbSection.SelectedIndex = 0;
            filling = false;
        }

        private void FillMeasures()
        {
            string previous = cmbMeasure.SelectedItem?.ToString() ?? "";
            cmbMeasure.Items.Clear();
            cmbMeasure.Items.Add(new Measure("final", 0, "", false));
            foreach (string comp in DatabaseHelper.GetComponentNames(Owner))
                cmbMeasure.Items.Add(new Measure("component", 0, comp, false));
            foreach (var e in DatabaseHelper.GetExamsByTerm(SelectedTermId, includeManual: true))
                cmbMeasure.Items.Add(new Measure("exam", e.Id, e.Title, e.IsManual));

            int index = 0;
            for (int i = 0; i < cmbMeasure.Items.Count; i++)
                if (cmbMeasure.Items[i].ToString() == previous) index = i;
            cmbMeasure.SelectedIndex = index;
        }

        private List<Student> ScopedStudents()
        {
            string grade = cmbGrade.SelectedItem as string ?? AllGrades;
            string section = cmbSection.SelectedItem as string ?? AllSections;
            return DatabaseHelper.GetStudents()
                .Where(s => (grade == AllGrades || s.GradeLevel == grade) &&
                            (section == AllSections || string.Equals(s.Section, section, StringComparison.OrdinalIgnoreCase)))
                .ToList();
        }

        private void RefreshAll()
        {
            var students = ScopedStudents();
            var scores = DatabaseHelper.GetRecordedScoresByTerm(SelectedTermId);
            var summaries = GradeCalculator.ComputeAll(students, Owner, scores);
            RefreshAnalytics(summaries, scores);
            RefreshRecord(summaries);
        }

        private Control BuildAnalyticsTab()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(16, 12, 16, 12) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Absolute, UiHelper.Px(this, 190)));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            cmbMeasure.SelectedIndexChanged += (s, e) => RefreshAll();
            UiHelper.StyleButton(btnItems, "Item analysis...");
            btnItems.Click += (s, e) => ShowItemAnalysis();
            UiHelper.StyleButton(btnExportRank, "Export ranking (CSV)");
            btnExportRank.Click += (s, e) => ExportGrid(gridRank, $"Ranking{SelectedTermSuffix}.csv");

            var top = UiHelper.Row(
                UiHelper.Field("What to analyse", cmbMeasure, UiHelper.Px(this, 400)),
                UiHelper.Field(" ", btnItems, 0),
                UiHelper.Field(" ", btnExportRank, 0));
            t.Controls.Add(top, 0, 0);

            tiles.AutoSize = true;
            tiles.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            tiles.FlowDirection = FlowDirection.LeftToRight;
            tiles.WrapContents = true;
            tiles.Margin = new Padding(0, 8, 0, 0);
            t.Controls.Add(tiles, 0, 1);

            chart.Dock = DockStyle.Fill;
            chart.Margin = new Padding(0, 4, 0, 8);
            t.Controls.Add(chart, 0, 2);

            gridRank.Dock = DockStyle.Fill;
            ConfigureReadOnlyGrid(gridRank);
            t.Controls.Add(gridRank, 0, 3);

            lblNote.AutoSize = true;
            lblNote.ForeColor = Color.FromArgb(95, 99, 104);
            lblNote.Margin = new Padding(0, 6, 0, 0);
            t.Controls.Add(lblNote, 0, 4);

            return t;
        }

        private void RefreshAnalytics(List<GradeSummary> summaries, List<RecordedScore> scores)
        {
            if (cmbMeasure.SelectedItem is not Measure measure) return;

            var rows = new List<(Student S, double? Value, string Remark)>();
            double passMark = summaries.Count > 0 ? summaries[0].Scheme.PassingMark : 75;

            foreach (var sum in summaries)
            {
                double? value = null;
                string remark = "";
                switch (measure.Kind)
                {
                    case "final":
                        value = sum.Final;
                        remark = sum.Passed == true ? "Passed" : sum.Passed == false ? "Below passing" : "No grades yet";
                        if (value.HasValue && !sum.Complete) remark += " (incomplete)";
                        break;
                    case "component":
                        value = sum.Components.FirstOrDefault(c => string.Equals(c.Name, measure.Name, StringComparison.OrdinalIgnoreCase))?.Percent;
                        remark = value.HasValue ? (value.Value >= passMark ? "At/above passing" : "Below passing") : "No grades yet";
                        break;
                    default:
                        var sc = scores.FirstOrDefault(x => x.StudentId == sum.Student.Id && x.ExamId == measure.ExamId);
                        if (sc != null && sc.Total > 0) value = 100.0 * sc.Score / sc.Total;
                        remark = value.HasValue ? (value.Value >= passMark ? "At/above passing" : "Below passing") : "No grade yet";
                        break;
                }
                rows.Add((sum.Student, value, remark));
            }

            var withValue = rows.Where(r => r.Value.HasValue).ToList();
            StatsSummary? stats = GradeMath.Summarize(withValue.Select(r => r.Value!.Value));

            tiles.Controls.Clear();
            if (stats == null)
            {
                tiles.Controls.Add(new Tile(this, "Students counted", $"0 of {rows.Count}", "no grades recorded for this selection yet"));
            }
            else
            {
                string unit = measure.Kind == "final" ? "" : "%";
                string Show(double v) => GradeMath.Fmt(v, 2) + unit;
                var best = withValue.OrderByDescending(r => r.Value).First();
                var worst = withValue.OrderBy(r => r.Value).First();
                int passed = withValue.Count(r => r.Value!.Value >= passMark);

                tiles.Controls.Add(new Tile(this, "Students counted", $"{stats.Count} of {rows.Count}", ""));
                tiles.Controls.Add(new Tile(this, "Mean (average)", Show(stats.Mean), ""));
                tiles.Controls.Add(new Tile(this, "Median (middle)", Show(stats.Median), ""));
                tiles.Controls.Add(new Tile(this, "Mode (most common)",
                    stats.Modes.Count == 0 ? "none" : string.Join(", ", stats.Modes.Select(Show)),
                    stats.Modes.Count == 0 ? "every value is different" : $"appears {stats.ModeFrequency} times"));
                tiles.Controls.Add(new Tile(this, "Std. deviation", GradeMath.Fmt(stats.StdDevSample, 2), "how spread out the class is"));
                tiles.Controls.Add(new Tile(this, "Highest", Show(stats.Max), best.S.Name));
                tiles.Controls.Add(new Tile(this, "Lowest", Show(stats.Min), worst.S.Name));
                tiles.Controls.Add(new Tile(this, $"At or above {GradeMath.Fmt(passMark, 1)}",
                    $"{passed} of {stats.Count}", $"{GradeMath.Fmt(100.0 * passed / stats.Count, 1)}%"));
            }

            string[] labels = { "Below 60", "60-69", "70-79", "80-89", "90-100" };
            int[] counts = new int[5];
            foreach (var r in withValue)
            {
                double v = r.Value!.Value;
                int bin = v < 60 ? 0 : v < 70 ? 1 : v < 80 ? 2 : v < 90 ? 3 : 4;
                counts[bin]++;
            }
            string termLabel = cmbTerm.SelectedItem is TermInfo t ? t.ToString() : AllTerms;
            chart.SetData(labels, counts, $"Number of students in each score band ({termLabel})");

            gridRank.Columns.Clear();
            gridRank.Columns.Add("rank", "Rank");
            gridRank.Columns.Add("student", "Student");
            gridRank.Columns.Add("class", "Class");
            gridRank.Columns.Add("value", measure.Kind == "final" ? "Final grade" : "Score (%)");
            gridRank.Columns.Add("remark", "Remarks");
            gridRank.Columns[0].FillWeight = 40;
            gridRank.Columns[1].FillWeight = 190;
            gridRank.Columns[2].FillWeight = 110;
            gridRank.Columns[3].FillWeight = 70;
            gridRank.Columns[4].FillWeight = 120;

            var ranked = rows.OrderByDescending(r => r.Value.HasValue).ThenByDescending(r => r.Value ?? 0)
                             .ThenBy(r => r.S.Name, StringComparer.OrdinalIgnoreCase).ToList();
            int rank = 0, position = 0;
            double? previous = null;
            foreach (var r in ranked)
            {
                position++;
                string rankText = "\u2014";
                if (r.Value.HasValue)
                {
                    if (previous == null || Math.Abs(previous.Value - r.Value.Value) > 0.0001) rank = position;
                    previous = r.Value;
                    rankText = rank.ToString();
                }
                string cls = (r.S.GradeLevel + (r.S.Section.Length > 0 ? " - " + r.S.Section : "")).Trim();
                gridRank.Rows.Add(rankText, r.S.Name, cls, r.Value.HasValue ? GradeMath.Fmt(r.Value.Value, 2) : "\u2014", r.Remark);
            }

            btnItems.Enabled = measure.Kind == "exam" && !measure.IsManual;

            lblNote.Text = measure.Kind switch
            {
                "final" => $"Final grade ({termLabel}) uses your grading weights (Grading weights...). Students with no recorded grades are not counted.",
                "component" => $"Score (%) ({termLabel}) = total score / total points of the assessments in this component.",
                _ => $"Score (%) ({termLabel}) = the grade you recorded for this assessment, as a percentage of its total."
            };
        }

        private void ShowItemAnalysis()
        {
            if (cmbMeasure.SelectedItem is not Measure m || m.Kind != "exam" || m.IsManual) return;

            var items = DatabaseHelper.GetItemAnalysis(m.ExamId);
            if (items.Count == 0)
            {
                MessageBox.Show(this, "There are no scanned results for this exam yet, so there is nothing to analyse.",
                    "Item analysis", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            using var f = new ItemAnalysisForm(m.Name, items);
            f.ShowDialog(this);
        }

        private Control BuildRecordTab()
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(16, 12, 16, 12) };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            UiHelper.StyleButton(btnExportRecord, "Export class record (CSV for Excel)", primary: true);
            btnExportRecord.Click += (s, e) => ExportGrid(gridRecord, $"ClassRecord{SelectedTermSuffix}.csv");
            t.Controls.Add(UiHelper.Row(btnExportRecord), 0, 0);

            gridRecord.Dock = DockStyle.Fill;
            ConfigureReadOnlyGrid(gridRecord);
            t.Controls.Add(gridRecord, 0, 1);

            lblRecordNote.AutoSize = true;
            lblRecordNote.ForeColor = Color.FromArgb(95, 99, 104);
            lblRecordNote.Margin = new Padding(0, 6, 0, 0);
            t.Controls.Add(lblRecordNote, 0, 2);
            return t;
        }

        private void RefreshRecord(List<GradeSummary> summaries)
        {
            gridRecord.Columns.Clear();
            gridRecord.Columns.Add("student", "Student");
            gridRecord.Columns.Add("lrn", "LRN");

            var components = new List<string>();
            foreach (var sum in summaries)
                foreach (var c in sum.Components)
                    if (!components.Contains(c.Name, StringComparer.OrdinalIgnoreCase)) components.Add(c.Name);
            foreach (string name in components) gridRecord.Columns.Add("c_" + name, name + " (%)");

            gridRecord.Columns.Add("initial", "Initial grade");
            gridRecord.Columns.Add("final", "Final grade");
            gridRecord.Columns.Add("remarks", "Remarks");

            foreach (var sum in summaries)
            {
                var cells = new List<object> { sum.Student.Name, sum.Student.Lrn };
                foreach (string name in components)
                {
                    var c = sum.Components.FirstOrDefault(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase));
                    cells.Add(c?.Percent.HasValue == true ? GradeMath.Fmt(c.Percent!.Value, 1) : "");
                }
                cells.Add(sum.Initial.HasValue ? GradeMath.Fmt(sum.Initial.Value, 2) : "");
                cells.Add(sum.Final.HasValue ? GradeMath.Fmt(sum.Final.Value, 2) : "");
                cells.Add(!sum.Final.HasValue ? "No grades yet"
                          : (sum.Passed == true ? "Passed" : "Below passing") + (sum.Complete ? "" : " (incomplete)"));
                gridRecord.Rows.Add(cells.ToArray());
            }

            string termLabel = cmbTerm.SelectedItem is TermInfo t ? t.ToString() : AllTerms;
            lblRecordNote.Text = summaries.Count == 0
                ? "No students in this selection."
                : $"Showing {termLabel}. Each student is graded with the weights of their own class.";
        }

        private Control BuildCalculatorsTab()
        {
            var host = new SmoothPanel { Dock = DockStyle.Fill, BackColor = Color.White };
            var t = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(20, 16, 20, 16)
            };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            UiHelper.AddRow(t, new Label
            {
                Text = "Mean, median & mode calculator",
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            });
            UiHelper.AddRow(t, new Label
            {
                Text = "Type or paste any numbers: separate them with spaces, commas or new lines (decimals use a dot, like 85.5).",
                AutoSize = true,
                ForeColor = Color.FromArgb(95, 99, 104),
                Margin = new Padding(0, 2, 0, 6)
            });

            txtNumbers.Multiline = true;
            txtNumbers.ScrollBars = ScrollBars.Vertical;
            txtNumbers.Dock = DockStyle.Fill;
            txtNumbers.Height = UiHelper.Px(this, 110);
            txtNumbers.PlaceholderText = "85, 90, 78, 92, 90, 88 ...";
            UiHelper.AddRow(t, txtNumbers);

            var btnCalc = new Button();
            var btnClear = new Button();
            UiHelper.StyleButton(btnCalc, "Calculate", primary: true);
            UiHelper.StyleButton(btnClear, "Clear");
            btnCalc.Click += (s, e) => CalculateStats();
            btnClear.Click += (s, e) => { txtNumbers.Clear(); txtStatsOut.Clear(); };
            var rowBtn = UiHelper.Row(btnCalc, btnClear);
            rowBtn.Margin = new Padding(0, 8, 0, 8);
            UiHelper.AddRow(t, rowBtn);

            txtStatsOut.Multiline = true;
            txtStatsOut.ReadOnly = true;
            txtStatsOut.ScrollBars = ScrollBars.Vertical;
            txtStatsOut.BackColor = Color.FromArgb(246, 248, 251);
            txtStatsOut.Dock = DockStyle.Fill;
            txtStatsOut.Height = UiHelper.Px(this, 200);
            UiHelper.AddRow(t, txtStatsOut);

            UiHelper.AddRow(t, new Label
            {
                Text = "Score to percent and DepEd grade",
                AutoSize = true,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                Margin = new Padding(0, 28, 0, 2)
            });
            numScore.DecimalPlaces = 2;
            numScore.Maximum = 100000;
            numScore.Value = 40;
            numTotal.DecimalPlaces = 2;
            numTotal.Minimum = 1;
            numTotal.Maximum = 100000;
            numTotal.Value = 50;
            numScore.ValueChanged += (s, e) => UpdatePercent();
            numTotal.ValueChanged += (s, e) => UpdatePercent();
            var rowPct = UiHelper.Row(
                UiHelper.Field("Score", numScore, UiHelper.Px(this, 120)),
                UiHelper.Field("out of", numTotal, UiHelper.Px(this, 120)));
            UiHelper.AddRow(t, rowPct);

            lblPercentOut.AutoSize = true;
            lblPercentOut.Font = new Font("Segoe UI", 12f, FontStyle.Bold);
            lblPercentOut.Margin = new Padding(0, 8, 0, 0);
            UiHelper.AddRow(t, lblPercentOut);
            UpdatePercent();

            host.Controls.Add(t);
            return host;
        }

        private void CalculateStats()
        {
            if (!GradeMath.TryParseNumbers(txtNumbers.Text, out var values, out var invalid))
            {
                txtStatsOut.Text = values.Count == 0 && invalid.Count == 0
                    ? "Type some numbers first."
                    : "These could not be read as numbers: " + string.Join(", ", invalid.Take(8)) +
                      (invalid.Count > 8 ? " ..." : "") + Environment.NewLine +
                      "Use dots for decimals (85.5) and separate numbers with spaces, commas or new lines.";
                return;
            }

            StatsSummary st = GradeMath.Summarize(values)!;
            var sb = new StringBuilder();
            sb.AppendLine($"Count:   {st.Count}");
            sb.AppendLine($"Sum:     {GradeMath.Fmt(st.Sum)}");
            sb.AppendLine($"Mean:    {GradeMath.Fmt(st.Mean)}");
            sb.AppendLine($"Median:  {GradeMath.Fmt(st.Median)}");
            sb.AppendLine(st.Modes.Count == 0
                ? "Mode:    none (every value appears only once)"
                : $"Mode:    {string.Join(", ", st.Modes.Select(m => GradeMath.Fmt(m)))}  (appears {st.ModeFrequency} times)");
            sb.AppendLine($"Lowest:  {GradeMath.Fmt(st.Min)}     Highest: {GradeMath.Fmt(st.Max)}     Range: {GradeMath.Fmt(st.Range)}");
            sb.AppendLine($"Standard deviation:  {GradeMath.Fmt(st.StdDevSample)} (sample)   {GradeMath.Fmt(st.StdDevPopulation)} (population)");
            sb.AppendLine();
            sb.AppendLine("Sorted: " + string.Join(", ", values.OrderBy(v => v).Select(v => GradeMath.Fmt(v))));
            txtStatsOut.Text = sb.ToString();
        }

        private void UpdatePercent()
        {
            double total = (double)numTotal.Value;
            double pct = total > 0 ? 100.0 * (double)numScore.Value / total : 0;
            if (pct > 100)
            {
                lblPercentOut.ForeColor = Color.FromArgb(197, 34, 31);
                lblPercentOut.Text = "The score is higher than the total.";
                return;
            }
            int transmuted = GradeMath.Transmute(pct);
            lblPercentOut.ForeColor = Color.FromArgb(32, 33, 36);
            lblPercentOut.Text = $"{GradeMath.Fmt(pct, 2)}%   \u2192   DepEd grade {transmuted}  ({GradeMath.Descriptor(transmuted)})";
        }

        private void ConfigureReadOnlyGrid(DataGridView g)
        {
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.RowHeadersVisible = false;
            g.BackgroundColor = Color.White;
            g.BorderStyle = BorderStyle.FixedSingle;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.RowTemplate.Height = UiHelper.Px(this, 28);
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        }

        private void ExportGrid(DataGridView g, string suggestedName)
        {
            if (g.Rows.Count == 0)
            {
                MessageBox.Show(this, "Nothing to export.");
                return;
            }
            using var dlg = new SaveFileDialog { Filter = "CSV Files (*.csv)|*.csv", FileName = suggestedName };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var cols = g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible).ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols.Select(c => Csv(c.HeaderText))));
            foreach (DataGridViewRow r in g.Rows)
                sb.AppendLine(string.Join(",", cols.Select(c => Csv(Convert.ToString(r.Cells[c.Index].Value) ?? ""))));

            try
            {
                File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
                MessageBox.Show(this, "Exported.");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not save the file: " + ex.Message + Environment.NewLine +
                                      "If it is open in Excel, close it and try again.");
            }
        }

        private static string Csv(string s) =>
            s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;

        private sealed class Tile : FlowLayoutPanel
        {
            public Tile(Control owner, string title, string value, string sub)
            {
                AutoSize = true;
                AutoSizeMode = AutoSizeMode.GrowAndShrink;
                FlowDirection = FlowDirection.TopDown;
                WrapContents = false;
                BackColor = Color.FromArgb(246, 248, 251);
                Padding = new Padding(12, 8, 16, 8);
                Margin = new Padding(0, 0, 10, 10);
                MinimumSize = new Size(UiHelper.Px(owner, 130), 0);

                Controls.Add(new Label { Text = title, AutoSize = true, ForeColor = Color.FromArgb(95, 99, 104), Margin = new Padding(0) });
                Controls.Add(new Label
                {
                    Text = value,
                    AutoSize = true,
                    Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                    ForeColor = Color.FromArgb(32, 33, 36),
                    Margin = new Padding(0, 2, 0, 0)
                });
                if (sub.Length > 0)
                    Controls.Add(new Label
                    {
                        Text = sub,
                        AutoSize = true,
                        Font = new Font("Segoe UI", 8.5f),
                        ForeColor = Color.FromArgb(110, 118, 130),
                        Margin = new Padding(0, 2, 0, 0)
                    });
            }
        }
    }

}
