using System.Data;
using System.Text;
using OMR_Form.Services;

namespace OMR_Form
{
    public class ResultsForm : Form
    {
        private const string AllTermsLabel = "All terms";

        private readonly ComboBox cmbTerm = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbExam = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly CheckBox chkBin = new();
        private readonly DataGridView grid = new();
        private readonly Button btnExport = new();
        private readonly Button btnDelete = new();
        private readonly Button btnRestore = new();
        private readonly Button btnPurge = new();
        private readonly Button btnEmptyBin = new();
        private readonly Label lblStatus = new();
        private readonly Panel dividerHost = new() { Dock = DockStyle.Top, Height = 32 };
        private DataTable? current;
        private bool fillingTerms;

        private bool InBin => chkBin.Checked;

        public ResultsForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = "School OMR - Results";
            Size = new Size(UiHelper.Px(this, 1100), UiHelper.Px(this, 700));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            cmbTerm.SelectedIndexChanged += (s, e) => { if (!fillingTerms) LoadExams(); };
            cmbExam.SelectedIndexChanged += (s, e) => LoadResults();

            chkBin.Text = "Show recycle bin";
            chkBin.AutoSize = true;
            chkBin.Margin = new Padding(20, 28, 0, 0);
            chkBin.CheckedChanged += (s, e) => LoadResults();

            var top = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(16, 12, 16, 8)
            };
            top.Controls.Add(UiHelper.Field("Term", cmbTerm, UiHelper.Px(this, 180)));
            top.Controls.Add(UiHelper.Field("Exam", cmbExam, UiHelper.Px(this, 360)));
            top.Controls.Add(chkBin);

            UiHelper.StyleButton(btnExport, "Export CSV (Excel)", primary: true);
            btnExport.Click += BtnExport_Click;

            UiHelper.StyleButton(btnDelete, "Delete selected");
            btnDelete.ForeColor = Color.FromArgb(197, 34, 31);
            btnDelete.Click += (s, e) => DeleteSelected();

            UiHelper.StyleButton(btnRestore, "Restore selected");
            btnRestore.Click += (s, e) => RestoreSelected();

            UiHelper.StyleButton(btnPurge, "Delete permanently...");
            btnPurge.ForeColor = Color.FromArgb(197, 34, 31);
            btnPurge.Click += (s, e) => PurgeSelected();

            UiHelper.StyleButton(btnEmptyBin, "Empty recycle bin...");
            btnEmptyBin.ForeColor = Color.FromArgb(197, 34, 31);
            btnEmptyBin.Click += (s, e) => EmptyBin();

            lblStatus.AutoSize = true;
            lblStatus.Margin = new Padding(8, 8, 0, 0);
            lblStatus.ForeColor = Color.FromArgb(95, 99, 104);

            var bottom = new FlowLayoutPanel
            {
                Dock = DockStyle.Bottom,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                Padding = new Padding(16, 8, 16, 8)
            };
            bottom.Controls.AddRange(new Control[] { btnExport, btnDelete, btnRestore, btnPurge, btnEmptyBin, lblStatus });

            grid.Dock = DockStyle.Fill;
            grid.ReadOnly = true;
            grid.AllowUserToAddRows = false;
            grid.AllowUserToDeleteRows = false;
            grid.MultiSelect = true;
            grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.AllCells;
            grid.BackgroundColor = Color.White;
            grid.SelectionChanged += (s, e) => UpdateButtons();

            Controls.Add(grid);
            Controls.Add(dividerHost);
            Controls.Add(bottom);
            Controls.Add(top);

            FillTerms();
            LoadExams();
        }

        private void FillTerms()
        {
            fillingTerms = true;
            cmbTerm.Items.Clear();
            cmbTerm.Items.Add(AllTermsLabel);
            int selectIndex = 0;
            foreach (var t in DatabaseHelper.GetTerms())
            {
                int idx = cmbTerm.Items.Add(t);
                if (t.Id == AppSession.ActiveTermId) selectIndex = idx;
            }
            cmbTerm.SelectedIndex = selectIndex;
            fillingTerms = false;
        }

        private int? SelectedTermId => (cmbTerm.SelectedItem as TermInfo)?.Id;

        private void UpdateDivider()
        {
            dividerHost.Controls.Clear();
            string label = cmbTerm.SelectedItem is TermInfo t ? t.ToString() : AllTermsLabel;
            string sub = InBin ? "Recycle bin" : "Scanned results";
            var d = UiHelper.TermDivider(label, sub, Color.FromArgb(139, 92, 246));
            d.Dock = DockStyle.Fill;
            dividerHost.Controls.Add(d);
        }

        private void LoadExams()
        {
            cmbExam.Items.Clear();
            foreach (var ex in DatabaseHelper.GetExamsByTerm(SelectedTermId, includeManual: false))
                cmbExam.Items.Add(ex);

            if (cmbExam.Items.Count > 0)
            {
                cmbExam.SelectedIndex = 0;
            }
            else
            {
                current = null;
                grid.DataSource = null;
                UpdateDivider();
                UpdateButtons();
            }
        }

        private void LoadResults()
        {
            UpdateDivider();
            if (cmbExam.SelectedItem is not ExamInfo exam) return;
            current = DatabaseHelper.GetResultsTable(exam.Id, InBin);
            grid.DataSource = current;
            if (grid.Columns.Contains("Id")) grid.Columns["Id"]!.Visible = false;
            UpdateButtons();
        }

        private List<int> SelectedIds() =>
            grid.SelectedRows.Cast<DataGridViewRow>()
                .Select(r => Convert.ToInt32(r.Cells["Id"].Value))
                .ToList();

        private string DescribeSelection(int max = 5)
        {
            var names = grid.SelectedRows.Cast<DataGridViewRow>()
                .Select(r =>
                {
                    string name = Convert.ToString(r.Cells["Name"].Value) ?? "";
                    string id = Convert.ToString(r.Cells["LRN / ID"].Value) ?? "";
                    return name.Length > 0 ? name : id;
                })
                .Take(max).ToList();
            int more = grid.SelectedRows.Count - names.Count;
            string text = string.Join(", ", names);
            return more > 0 ? text + $" and {more} more" : text;
        }

        private void UpdateButtons()
        {
            bool any = grid.SelectedRows.Count > 0;
            int binCount = cmbExam.SelectedItem is ExamInfo ex ? DatabaseHelper.CountDeletedResults(ex.Id) : 0;

            btnDelete.Visible = !InBin;
            btnRestore.Visible = InBin;
            btnPurge.Visible = InBin;
            btnEmptyBin.Visible = InBin;

            btnDelete.Enabled = any;
            btnRestore.Enabled = any;
            btnPurge.Enabled = any;
            btnEmptyBin.Enabled = binCount > 0;

            lblStatus.Text = InBin
                ? $"Recycle bin: {binCount} result(s) for this exam."
                : (binCount > 0 ? $"{binCount} deleted result(s) are in the recycle bin." : "");
        }

        private void DeleteSelected()
        {
            var ids = SelectedIds();
            if (ids.Count == 0)
            {
                MessageBox.Show(this, "Click a row first (Ctrl or Shift + click to pick several), then press Delete selected.",
                    "Delete", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            var answer = MessageBox.Show(this,
                $"Move {ids.Count} result(s) to the recycle bin?" + Environment.NewLine + Environment.NewLine +
                DescribeSelection() + Environment.NewLine + Environment.NewLine +
                "They will no longer show here, in analytics, or as scanned scores. " +
                "You can bring them back any time from \"Show recycle bin\". " +
                "Grades you already recorded for students are not changed.",
                "Move to recycle bin", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
            if (answer != DialogResult.Yes) return;

            int moved = DatabaseHelper.SoftDeleteResults(ids);
            LoadResults();
            lblStatus.Text = $"Moved {moved} result(s) to the recycle bin. Tick \"Show recycle bin\" to restore them.";
        }

        private void RestoreSelected()
        {
            var ids = SelectedIds();
            if (ids.Count == 0) return;

            int restored = DatabaseHelper.RestoreResults(ids);
            LoadResults();
            lblStatus.Text = $"Restored {restored} result(s).";
        }

        private void PurgeSelected()
        {
            var ids = SelectedIds();
            if (ids.Count == 0) return;

            bool ok = TypeToConfirmDialog.Ask(this, "Delete permanently",
                $"This will permanently erase {ids.Count} scanned result(s):" + Environment.NewLine +
                DescribeSelection() + Environment.NewLine + Environment.NewLine +
                "This cannot be undone. Grades you recorded for students are not affected.",
                "DELETE");
            if (!ok) return;

            int purged = DatabaseHelper.PurgeResults(ids);
            LoadResults();
            lblStatus.Text = $"Permanently deleted {purged} result(s).";
        }

        private void EmptyBin()
        {
            if (cmbExam.SelectedItem is not ExamInfo exam) return;
            var ids = DatabaseHelper.GetDeletedResultIds(exam.Id);
            if (ids.Count == 0) return;

            bool ok = TypeToConfirmDialog.Ask(this, "Empty recycle bin",
                $"This will permanently erase all {ids.Count} result(s) in the recycle bin for \"{exam.Title}\"." +
                Environment.NewLine + Environment.NewLine + "This cannot be undone.",
                "DELETE");
            if (!ok) return;

            int purged = DatabaseHelper.PurgeResults(ids);
            LoadResults();
            lblStatus.Text = $"Recycle bin emptied ({purged} result(s) erased).";
        }

        private void BtnExport_Click(object? sender, EventArgs e)
        {
            if (current == null || current.Rows.Count == 0)
            {
                MessageBox.Show(this, "Nothing to export.");
                return;
            }

            string suffix = cmbTerm.SelectedItem is TermInfo t ? "_" + t.Name.Replace(" ", "") : "_AllTerms";
            using var dlg = new SaveFileDialog
            {
                Filter = "CSV Files (*.csv)|*.csv",
                FileName = (InBin ? "DeletedResults" : "Results") + suffix + ".csv"
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            var cols = current.Columns.Cast<DataColumn>().Where(c => c.ColumnName != "Id").ToList();
            var sb = new StringBuilder();
            sb.AppendLine(string.Join(",", cols.Select(c => Csv(c.ColumnName))));
            foreach (DataRow row in current.Rows)
                sb.AppendLine(string.Join(",", cols.Select(c => Csv(Convert.ToString(row[c]) ?? ""))));

            File.WriteAllText(dlg.FileName, sb.ToString(), new UTF8Encoding(true));
            MessageBox.Show(this, "Exported.");
        }

        private static string Csv(string s) =>
            s.Contains(',') || s.Contains('"') || s.Contains('\n') ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
    }
}
