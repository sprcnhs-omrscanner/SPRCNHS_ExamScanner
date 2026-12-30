using System.Globalization;
using OMR_Form.Services;

namespace OMR_Form
{
    internal sealed class AssessmentDialog : Form
    {
        private readonly TextBox txtTitle = new() { PlaceholderText = "e.g. Performance Task 1 - Poster" };
        private readonly ComboBox cmbComponent = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly NumericUpDown numPoints = new() { Minimum = 1, Maximum = 1000, Value = 50 };

        public string AssessmentTitle => txtTitle.Text.Trim();
        public string Component => cmbComponent.SelectedItem as string ?? "";
        public int Points => (int)numPoints.Value;

        public AssessmentDialog(IEnumerable<string> components)
        {
            Icon = AssetLoader.AppIcon;
            Text = "Add manual assessment";
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            cmbComponent.Items.AddRange(components.Cast<object>().ToArray());
            if (cmbComponent.Items.Count > 0) cmbComponent.SelectedIndex = 0;

            var ok = new Button();
            var cancel = new Button();
            UiHelper.StyleButton(ok, "Add", primary: true);
            UiHelper.StyleButton(cancel, "Cancel");
            ok.Click += (s, e) =>
            {
                if (AssessmentTitle.Length == 0)
                {
                    MessageBox.Show(this, "Enter a title for the assessment.");
                    return;
                }
                if (cmbComponent.SelectedIndex < 0)
                {
                    MessageBox.Show(this, "Choose which component it counts toward.");
                    return;
                }
                DialogResult = DialogResult.OK;
            };
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(20)
            };
            panel.Controls.Add(UiHelper.Field("Title", txtTitle, UiHelper.Px(this, 360)));
            panel.Controls.Add(UiHelper.Field("Counts toward", cmbComponent, UiHelper.Px(this, 360)));
            panel.Controls.Add(UiHelper.Field("Total points", numPoints, UiHelper.Px(this, 110)));
            var row = UiHelper.Row(ok, cancel);
            row.Margin = new Padding(0, 12, 0, 0);
            panel.Controls.Add(row);
            Controls.Add(panel);
        }
    }
}
