using System.Globalization;
using System.Text;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class ItemAnalysisForm : Form
    {
        public ItemAnalysisForm(string examTitle, List<ItemStat> items)
        {
            Icon = AssetLoader.AppIcon;
            Text = "Item analysis - " + examTitle;
            Size = new Size(UiHelper.Px(this, 820), UiHelper.Px(this, 640));
            MinimumSize = new Size(UiHelper.Px(this, 640), UiHelper.Px(this, 420));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            double avg = items.Average(i => i.Total > 0 ? 100.0 * i.Correct / i.Total : 0);
            int difficult = items.Count(i => i.Total > 0 && 100.0 * i.Correct / i.Total < 30);
            int easy = items.Count(i => i.Total > 0 && 100.0 * i.Correct / i.Total >= 80);

            var note = new Label
            {
                Dock = DockStyle.Top,
                AutoSize = false,
                Height = UiHelper.Px(this, 92),
                Padding = new Padding(16, 12, 16, 4),
                ForeColor = Color.FromArgb(95, 99, 104),
                Text = $"{items.Count} items, {items.Max(i => i.Total)} students (latest scan of each). " +
                       $"Average correct: {GradeMath.Fmt(avg, 1)}%.  Easy items: {easy}.  Difficult items: {difficult}." +
                       Environment.NewLine +
                       "Easy = 80% or more got it right. Difficult = under 30%. Check difficult items: the answer key may be wrong, " +
                       "or the topic may need reteaching. The most common wrong answer shows which distractor attracted students."
            };

            var grid = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                AllowUserToResizeRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                BackgroundColor = Color.White,
                BorderStyle = BorderStyle.None,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill
            };
            grid.RowTemplate.Height = UiHelper.Px(this, 28);
            grid.Columns.Add("item", "Item");
            grid.Columns.Add("answered", "Students");
            grid.Columns.Add("correct", "Correct");
            grid.Columns.Add("pct", "% correct");
            grid.Columns.Add("level", "Level");
            grid.Columns.Add("wrong", "Most common wrong answer");

            foreach (var it in items)
            {
                double pct = it.Total > 0 ? 100.0 * it.Correct / it.Total : 0;
                string level = pct >= 80 ? "Easy" : pct < 30 ? "Difficult" : "Average";
                string wrong = it.MostChosenWrongCount > 0 ? $"{it.MostChosenWrong}  ({it.MostChosenWrongCount} students)" : "";
                int row = grid.Rows.Add(it.ItemNo, it.Total, it.Correct, GradeMath.Fmt(pct, 1) + "%", level, wrong);
                if (level == "Difficult") grid.Rows[row].DefaultCellStyle.BackColor = Color.FromArgb(253, 236, 234);
                else if (level == "Easy") grid.Rows[row].DefaultCellStyle.BackColor = Color.FromArgb(232, 245, 233);
            }

            Controls.Add(grid);
            Controls.Add(note);
        }
    }
}
