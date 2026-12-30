using System.Globalization;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class GradingForm : Form
    {
        private sealed record Scope(string Grade, string Section, string Label)
        {
            public override string ToString() => Label;
            public bool IsDefault => Grade.Length == 0 && Section.Length == 0;
        }

        private const string AllTerms = "All terms";
        private static string Owner => AppSession.TeacherEmail;

        private readonly ComboBox cmbScope = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label lblOrigin = new();
        private readonly DataGridView gridW = new();
        private readonly Label lblTotal = new();
        private readonly Label lblWMsg = new();
        private readonly CheckBox chkTransmute = new();
        private readonly NumericUpDown numPass = new();
        private readonly Button btnRemoveRow = new();
        private readonly Button btnSaveW = new();
        private readonly Button btnUseDefault = new();
        private readonly Button btnBuiltIn = new();
        private bool loadingW;

        private readonly ComboBox cmbTermA = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly DataGridView gridA = new();
        private readonly DataGridViewComboBoxColumn colComponent = new();
        private readonly Label lblAMsg = new();
        private readonly Button btnAddManual = new();
        private readonly Button btnDeleteAssessment = new();
        private bool loadingA;

        public GradingForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = "School OMR - Settings: Grading";
            Size = new Size(UiHelper.Px(this, 900), UiHelper.Px(this, 800));
            MinimumSize = new Size(UiHelper.Px(this, 720), UiHelper.Px(this, 560));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            var tabs = new TabControl { Dock = DockStyle.Fill };
            var tabW = new TabPage("Grading weights") { BackColor = Color.White };
            var tabA = new TabPage("Assessments") { BackColor = Color.White };
            tabW.Controls.Add(BuildWeightsTab());
            tabA.Controls.Add(BuildAssessmentsTab());
            tabs.TabPages.Add(tabW);
            tabs.TabPages.Add(tabA);
            Controls.Add(tabs);

            RefreshScopes(selectDefault: true);
            FillTermFilter();
            LoadAssessments();
        }

        private void FillTermFilter()
        {
            loadingA = true;
            cmbTermA.Items.Clear();
            cmbTermA.Items.Add(AllTerms);
            int idx = 0;
            foreach (var t in DatabaseHelper.GetTerms())
            {
                int i = cmbTermA.Items.Add(t);
                if (t.Id == AppSession.ActiveTermId) idx = i;
            }
            cmbTermA.SelectedIndex = idx;
            loadingA = false;
        }

        private int? SelectedTermId => (cmbTermA.SelectedItem as TermInfo)?.Id;

        private Control BuildWeightsTab()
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
                Text = "Set how much each part counts toward the final grade, for example Written Works / Quizzes 30%, " +
                       "Performance Tasks 50%, Term Exam 20%. The weights must add up to 100%. " +
                       "You can keep one set of weights for all your classes, or give a class its own.",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 72),
                ForeColor = Color.FromArgb(95, 99, 104)
            });

            cmbScope.SelectedIndexChanged += (s, e) => LoadScope();
            UiHelper.AddRow(t, UiHelper.Field("Apply these weights to", cmbScope, UiHelper.Px(this, 380)));

            lblOrigin.AutoSize = true;
            lblOrigin.Margin = new Padding(0, 4, 0, 8);
            UiHelper.AddRow(t, lblOrigin);

            ConfigureWeightsGrid();
            gridW.Dock = DockStyle.Fill;
            gridW.Height = UiHelper.Px(this, 220);
            UiHelper.AddRow(t, gridW);

            UiHelper.StyleButton(btnRemoveRow, "Remove selected row");
            btnRemoveRow.Click += (s, e) => RemoveSelectedWeightRow();
            lblTotal.AutoSize = true;
            lblTotal.Font = new Font(Font, FontStyle.Bold);
            lblTotal.Margin = new Padding(8, 8, 0, 0);
            var rowTools = UiHelper.Row(btnRemoveRow, lblTotal);
            rowTools.Margin = new Padding(0, 8, 0, 0);
            UiHelper.AddRow(t, rowTools);

            chkTransmute.Text = "Convert final grades to the DepEd 60-100 scale (transmutation)";
            chkTransmute.AutoSize = true;
            chkTransmute.Margin = new Padding(0, 14, 0, 0);
            UiHelper.AddRow(t, chkTransmute);

            numPass.Minimum = 0;
            numPass.Maximum = 100;
            numPass.DecimalPlaces = 1;
            numPass.Value = 75;
            var passField = UiHelper.Field("Passing mark", numPass, UiHelper.Px(this, 90));
            passField.Margin = new Padding(0, 10, 0, 0);
            UiHelper.AddRow(t, passField);

            UiHelper.StyleButton(btnSaveW, "Save weights", primary: true);
            btnSaveW.Click += (s, e) => SaveWeights();
            UiHelper.StyleButton(btnUseDefault, "Use my default for this class");
            btnUseDefault.Click += (s, e) => UseDefaultForClass();
            UiHelper.StyleButton(btnBuiltIn, "Fill in 30 / 50 / 20");
            btnBuiltIn.Click += (s, e) => FillBuiltIn();
            var rowButtons = UiHelper.Row(btnSaveW, btnUseDefault, btnBuiltIn);
            rowButtons.Margin = new Padding(0, 16, 0, 0);
            UiHelper.AddRow(t, rowButtons);

            lblWMsg.AutoSize = true;
            lblWMsg.Margin = new Padding(0, 10, 0, 0);
            UiHelper.AddRow(t, lblWMsg);

            host.Controls.Add(t);
            return host;
        }

        private void ConfigureWeightsGrid()
        {
            gridW.AllowUserToAddRows = true;
            gridW.AllowUserToDeleteRows = false;
            gridW.AllowUserToResizeRows = false;
            gridW.RowHeadersVisible = false;
            gridW.BackgroundColor = Color.White;
            gridW.BorderStyle = BorderStyle.FixedSingle;
            gridW.SelectionMode = DataGridViewSelectionMode.CellSelect;
            gridW.EditMode = DataGridViewEditMode.EditOnEnter;
            gridW.RowTemplate.Height = UiHelper.Px(this, 30);
            gridW.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridW.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            gridW.Columns.Add("name", "Component (the name teachers see)");
            gridW.Columns.Add("weight", "Weight (%)");
            gridW.Columns[0].FillWeight = 220;
            gridW.Columns[1].FillWeight = 80;
            foreach (DataGridViewColumn c in gridW.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;

            gridW.CellValueChanged += (s, e) => { if (!loadingW) UpdateTotal(); };
            gridW.RowsRemoved += (s, e) => { if (!loadingW) UpdateTotal(); };
            gridW.RowsAdded += (s, e) => { if (!loadingW) UpdateTotal(); };
        }

        private void RefreshScopes(bool selectDefault)
        {
            Scope? previous = cmbScope.SelectedItem as Scope;
            loadingW = true;
            cmbScope.Items.Clear();
            cmbScope.Items.Add(new Scope("", "", "All my classes (default)"));
            foreach (var (grade, section) in DatabaseHelper.GetClasses())
            {
                string label = (grade + (section.Length > 0 ? " - " + section : "")).Trim();
                bool custom = DatabaseHelper.GetExactScheme(Owner, grade, section) != null;
                cmbScope.Items.Add(new Scope(grade, section, label + (custom ? "   (own weights)" : "")));
            }

            int index = 0;
            if (!selectDefault && previous != null)
            {
                for (int i = 0; i < cmbScope.Items.Count; i++)
                    if (cmbScope.Items[i] is Scope sc && sc.Grade == previous.Grade && sc.Section == previous.Section) index = i;
            }
            cmbScope.SelectedIndex = index;
            loadingW = false;
            LoadScope();
        }

        private void LoadScope()
        {
            if (cmbScope.SelectedItem is not Scope scope) return;

            GradingScheme scheme = DatabaseHelper.GetScheme(Owner, scope.Grade, scope.Section);

            loadingW = true;
            gridW.Rows.Clear();
            foreach (var c in scheme.Components)
                gridW.Rows.Add(c.Name, GradeMath.Fmt(c.Weight, 2));
            chkTransmute.Checked = scheme.Transmute;
            numPass.Value = (decimal)Math.Clamp(scheme.PassingMark, 0, 100);
            loadingW = false;

            if (scope.IsDefault)
                lblOrigin.Text = scheme.Origin == "built-in"
                    ? "Nothing saved yet - showing the built-in 30 / 50 / 20. Press Save weights to keep your own."
                    : "These are your default weights. Every class uses them unless it has its own.";
            else
                lblOrigin.Text = scheme.Origin == "class"
                    ? $"{scope.Label.Replace("   (own weights)", "")} has its own weights."
                    : "This class currently uses your default weights. Change them and press Save weights to give it its own.";
            lblOrigin.ForeColor = Color.FromArgb(95, 99, 104);

            btnUseDefault.Enabled = !scope.IsDefault && scheme.Origin == "class";
            lblWMsg.Text = "";
            UpdateTotal();
        }

        private double ReadTotal()
        {
            double total = 0;
            foreach (DataGridViewRow r in gridW.Rows)
            {
                if (r.IsNewRow) continue;
                if (TryReadWeight(r, out double w)) total += w;
            }
            return total;
        }

        private static bool TryReadWeight(DataGridViewRow r, out double weight)
        {
            string text = Convert.ToString(r.Cells[1].Value)?.Trim() ?? "";
            return double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out weight) && weight >= 0;
        }

        private void UpdateTotal()
        {
            double total = ReadTotal();
            bool ok = Math.Abs(total - 100) < 0.01;
            lblTotal.Text = $"Total: {GradeMath.Fmt(total, 2)}%" + (ok ? "  \u2713" : "  (must be 100%)");
            lblTotal.ForeColor = ok ? Color.FromArgb(24, 128, 56) : Color.FromArgb(197, 34, 31);
        }

        private void RemoveSelectedWeightRow()
        {
            if (gridW.CurrentRow == null || gridW.CurrentRow.IsNewRow) return;
            gridW.Rows.Remove(gridW.CurrentRow);
            UpdateTotal();
        }

        private void FillBuiltIn()
        {
            var b = GradingScheme.BuiltIn();
            loadingW = true;
            gridW.Rows.Clear();
            foreach (var c in b.Components) gridW.Rows.Add(c.Name, GradeMath.Fmt(c.Weight, 2));
            loadingW = false;
            UpdateTotal();
            ShowWMsg("Filled in. Press Save weights to keep it.", false);
        }

        private void SaveWeights()
        {
            if (cmbScope.SelectedItem is not Scope scope) return;

            var comps = new List<SchemeComponent>();
            foreach (DataGridViewRow r in gridW.Rows)
            {
                if (r.IsNewRow) continue;
                string name = (Convert.ToString(r.Cells[0].Value) ?? "").Trim();
                if (name.Length == 0 && Convert.ToString(r.Cells[1].Value)?.Trim().Length is null or 0) continue;
                if (name.Length == 0) { ShowWMsg("Every row needs a component name.", true); return; }
                if (!TryReadWeight(r, out double w)) { ShowWMsg($"\"{name}\": the weight must be a number, 0 or more.", true); return; }
                if (comps.Any(c => string.Equals(c.Name, name, StringComparison.OrdinalIgnoreCase)))
                { ShowWMsg($"\"{name}\" appears twice. Each component needs its own name.", true); return; }
                comps.Add(new SchemeComponent(name, w));
            }

            if (comps.Count == 0) { ShowWMsg("Add at least one component.", true); return; }
            double total = comps.Sum(c => c.Weight);
            if (Math.Abs(total - 100) >= 0.01)
            { ShowWMsg($"The weights add up to {GradeMath.Fmt(total, 2)}%. They must add up to exactly 100%.", true); return; }

            var scheme = new GradingScheme
            {
                GradeLevel = scope.Grade,
                Section = scope.Section,
                Transmute = chkTransmute.Checked,
                PassingMark = (double)numPass.Value,
                Components = comps
            };

            try
            {
                DatabaseHelper.SaveScheme(Owner, scheme);
            }
            catch (Exception ex)
            {
                ShowWMsg("Could not save: " + ex.Message, true);
                return;
            }

            RefreshScopes(selectDefault: false);
            LoadAssessments();
            ShowWMsg("\u2713 Weights saved. Computed grades use them straight away.", false);
        }

        private void UseDefaultForClass()
        {
            if (cmbScope.SelectedItem is not Scope scope || scope.IsDefault) return;
            var answer = MessageBox.Show(this,
                $"Remove the separate weights for {scope.Label.Replace("   (own weights)", "")}?" + Environment.NewLine + Environment.NewLine +
                "The class will use your default weights again. No grades are deleted.",
                "Use default weights", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            DatabaseHelper.DeleteScheme(Owner, scope.Grade, scope.Section);
            RefreshScopes(selectDefault: false);
            ShowWMsg("This class now uses your default weights.", false);
        }

        private void ShowWMsg(string text, bool error)
        {
            lblWMsg.ForeColor = error ? Color.FromArgb(197, 34, 31) : Color.FromArgb(24, 128, 56);
            lblWMsg.Text = text;
        }

        private Control BuildAssessmentsTab()
        {
            var host = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };

            var top = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(20, 16, 20, 8)
            };
            top.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            UiHelper.AddRow(top, new Label
            {
                Text = "Choose which grading component each assessment counts toward. Scanned exams are created in Answer Key & Sheet Generator. " +
                       "Activities with no answer sheet are added here as manual assessments; then type each student's score in the Students module.",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 64),
                ForeColor = Color.FromArgb(95, 99, 104)
            });

            cmbTermA.SelectedIndexChanged += (s, e) => { if (!loadingA) LoadAssessments(); };
            UiHelper.StyleButton(btnAddManual, "Add manual assessment...", primary: true);
            btnAddManual.Click += (s, e) => AddManual();
            UiHelper.StyleButton(btnDeleteAssessment, "Delete selected assessment...");
            btnDeleteAssessment.ForeColor = Color.FromArgb(197, 34, 31);
            btnDeleteAssessment.Click += (s, e) => DeleteSelectedAssessment();
            UiHelper.AddRow(top, UiHelper.Row(
                UiHelper.Field("Term filter", cmbTermA, UiHelper.Px(this, 180)),
                UiHelper.Field(" ", btnAddManual, 0),
                UiHelper.Field(" ", btnDeleteAssessment, 0)));

            lblAMsg.AutoSize = true;
            lblAMsg.Margin = new Padding(0, 8, 0, 0);
            UiHelper.AddRow(top, lblAMsg);

            gridA.Dock = DockStyle.Fill;
            gridA.AllowUserToAddRows = false;
            gridA.AllowUserToDeleteRows = false;
            gridA.AllowUserToResizeRows = false;
            gridA.RowHeadersVisible = false;
            gridA.BackgroundColor = Color.White;
            gridA.BorderStyle = BorderStyle.None;
            gridA.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            gridA.MultiSelect = false;
            gridA.RowTemplate.Height = UiHelper.Px(this, 30);
            gridA.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            gridA.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;

            gridA.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "ID", ReadOnly = true, FillWeight = 35 });
            gridA.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Assessment", ReadOnly = true, FillWeight = 190 });
            gridA.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", ReadOnly = true, FillWeight = 65 });
            gridA.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Items / points", ReadOnly = true, FillWeight = 65 });
            colComponent.HeaderText = "Counts toward";
            colComponent.FillWeight = 155;
            colComponent.FlatStyle = FlatStyle.Flat;
            gridA.Columns.Add(colComponent);

            gridA.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (gridA.IsCurrentCellDirty) gridA.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            gridA.CellValueChanged += GridA_CellValueChanged;
            gridA.DataError += (s, e) => e.ThrowException = false;

            host.Controls.Add(gridA);
            host.Controls.Add(top);
            return host;
        }

        private void LoadAssessments()
        {
            loadingA = true;

            var all = DatabaseHelper.GetExamsByTerm(SelectedTermId, includeManual: true);
            var names = DatabaseHelper.GetComponentNames(Owner);
            foreach (var e in all)
                if (e.Component.Length > 0 && !names.Contains(e.Component, StringComparer.OrdinalIgnoreCase))
                    names.Add(e.Component);

            colComponent.Items.Clear();
            colComponent.Items.Add("");
            foreach (string n in names) colComponent.Items.Add(n);

            gridA.Rows.Clear();
            foreach (var e in all)
            {
                int i = gridA.Rows.Add(e.Id, e.Title, e.IsManual ? "Manual" : "Scanned", e.ItemCount.ToString(), e.Component);
                gridA.Rows[i].Tag = e;
            }
            loadingA = false;

            int unassigned = all.Count(a => a.Component.Length == 0);
            lblAMsg.ForeColor = unassigned > 0 ? Color.FromArgb(180, 83, 9) : Color.FromArgb(95, 99, 104);
            lblAMsg.Text = all.Count == 0
                ? "No assessments in this term yet."
                : unassigned > 0
                    ? $"{unassigned} assessment(s) are not assigned to a component, so they are not counted in computed grades."
                    : "All assessments are assigned.";
        }

        private void GridA_CellValueChanged(object? sender, DataGridViewCellEventArgs e)
        {
            if (loadingA || e.RowIndex < 0 || e.ColumnIndex != colComponent.Index) return;
            if (gridA.Rows[e.RowIndex].Tag is not ExamInfo exam) return;

            string component = Convert.ToString(gridA.Rows[e.RowIndex].Cells[colComponent.Index].Value) ?? "";
            DatabaseHelper.SetExamComponent(exam.Id, component);
            gridA.Rows[e.RowIndex].Tag = exam with { Component = component };

            int unassigned = gridA.Rows.Cast<DataGridViewRow>().Count(r => (Convert.ToString(r.Cells[colComponent.Index].Value) ?? "").Length == 0);
            lblAMsg.ForeColor = Color.FromArgb(24, 128, 56);
            lblAMsg.Text = $"\u2713 Saved. {unassigned} not assigned yet.";
        }

        private void AddManual()
        {
            var names = DatabaseHelper.GetComponentNames(Owner);
            using var dlg = new AssessmentDialog(names);
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            int targetTerm = SelectedTermId ?? AppSession.ActiveTermId;
            DatabaseHelper.CreateManualAssessment(dlg.AssessmentTitle, dlg.Points, dlg.Component, targetTerm);
            LoadAssessments();
            lblAMsg.ForeColor = Color.FromArgb(24, 128, 56);
            lblAMsg.Text = $"\u2713 Added \"{dlg.AssessmentTitle}\". Type each student's score in the Students module.";
        }

        private void DeleteSelectedAssessment()
        {
            if (gridA.CurrentRow?.Tag is not ExamInfo exam) return;

            if (exam.IsManual)
            {
                var answer = MessageBox.Show(this,
                    $"Delete \"{exam.Title}\"?" + Environment.NewLine + Environment.NewLine +
                    "All the scores you recorded for it will be deleted too. This cannot be undone.",
                    "Delete manual assessment", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (answer != DialogResult.Yes) return;

                DatabaseHelper.DeleteManualAssessment(exam.Id);
                LoadAssessments();
                return;
            }

            var (active, deleted, grades) = DatabaseHelper.GetExamDependencyCounts(exam.Id);
            bool ok = TypeToConfirmDialog.Ask(
                this,
                "Delete scanned exam",
                $"Permanently delete \"{exam.Title}\" ({exam.ItemCount} items) and its answer key?" +
                Environment.NewLine + Environment.NewLine +
                $"This will also remove: {active} active scan(s), {deleted} recycle-bin scan(s), and {grades} recorded grade(s)." +
                Environment.NewLine + Environment.NewLine +
                "This cannot be undone.",
                "DELETE");

            if (!ok) return;

            DatabaseHelper.DeleteScannedExam(exam.Id);
            LoadAssessments();
            lblAMsg.ForeColor = Color.FromArgb(24, 128, 56);
            lblAMsg.Text = $"\u2713 Deleted \"{exam.Title}\".";
        }
    }

}
