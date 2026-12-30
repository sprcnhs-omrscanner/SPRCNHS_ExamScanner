namespace OMR_Form
{
    /// <summary>
    /// A "type the word to confirm" box for things that cannot be undone. The button stays disabled
    /// until the exact word is typed, so a stray click or Enter key can never delete anything permanently.
    /// </summary>
    internal sealed class TypeToConfirmDialog : Form
    {
        private readonly TextBox txt = new();
        private readonly Button btnOk = new();

        private TypeToConfirmDialog(string title, string message, string word)
        {
            Icon = AssetLoader.AppIcon;
            Text = title;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            BackColor = Color.White;
            Font = new Font("Segoe UI", 10);
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var lbl = new Label
            {
                Text = message,
                AutoSize = true,
                MaximumSize = new Size(UiHelper.Px(this, 440), 0),
                Margin = new Padding(0, 0, 0, 12)
            };
            var prompt = new Label
            {
                Text = $"To continue, type {word} below:",
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 4)
            };
            txt.Width = UiHelper.Px(this, 200);

            UiHelper.StyleButton(btnOk, "Delete permanently");
            btnOk.ForeColor = Color.FromArgb(197, 34, 31);
            btnOk.Enabled = false;
            var cancel = new Button();
            UiHelper.StyleButton(cancel, "Cancel");

            txt.TextChanged += (s, e) => btnOk.Enabled = string.Equals(txt.Text.Trim(), word, StringComparison.OrdinalIgnoreCase);
            btnOk.Click += (s, e) => DialogResult = DialogResult.OK;
            cancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            CancelButton = cancel;     // Esc = cancel. There is deliberately no AcceptButton.

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(20)
            };
            panel.Controls.Add(lbl);
            panel.Controls.Add(prompt);
            panel.Controls.Add(txt);
            var row = UiHelper.Row(btnOk, cancel);
            row.Margin = new Padding(0, 14, 0, 0);
            panel.Controls.Add(row);
            Controls.Add(panel);
        }

        public static bool Ask(IWin32Window owner, string title, string message, string word)
        {
            using var dlg = new TypeToConfirmDialog(title, message, word);
            return dlg.ShowDialog(owner) == DialogResult.OK;
        }
    }
}
