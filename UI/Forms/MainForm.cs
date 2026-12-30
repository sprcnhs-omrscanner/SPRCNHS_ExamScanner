using System;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OMR_Form.Services;

namespace OMR_Form
{
    public partial class MainForm : Form
    {
        private Panel sidebar;
        private Panel topBar;
        private Panel contentPanel;
        private Label lblWelcome;
        private Label lblTitle;

        private ComboBox cmbTerm;
        private Button btnNewTerm;
        private Button btnRenameTerm;
        private Button btnDeleteTerm;
        private bool loadingTerms;

        // Navigation buttons
        private Button btnDashboard, btnStudents, btnAnswerKeys;
        private Button btnScanCheck, btnResults, btnAnalytics, btnSettings, btnTutorial, btnLock;

        public bool LockRequested { get; private set; }

        public MainForm(string email)
        {
            SuspendLayout();
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Icon = AssetLoader.AppIcon;
            BuildUI(email);

            ResumeLayout(false);
            PerformLayout();
        }

        private void BuildUI(string teacherName)
        {
            this.Text = "School OMR - Dashboard";
            this.Size = new Size(1440, 900);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.FormBorderStyle = FormBorderStyle.Sizable;
            this.WindowState = FormWindowState.Maximized;
            this.MaximizeBox = true;
            this.MinimizeBox = true;
            this.BackColor = Color.FromArgb(245, 247, 250);
            this.DoubleBuffered = true;

            // ========== TOP BAR ==========
            topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 70,
                BackColor = Color.FromArgb(15, 23, 42)
            };
            this.Controls.Add(topBar);

            Label lblAppName = new Label
            {
                Text = "School OMR",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = Color.White,
                AutoSize = true,
                Location = new Point(30, 12)
            };
            topBar.Controls.Add(lblAppName);

            Label lblAppSub = new Label
            {
                Text = "Examination Management System",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(30, 42)
            };
            topBar.Controls.Add(lblAppSub);

            var termBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false,
                Padding = new Padding(0, 19, 24, 0),
                BackColor = Color.Transparent
            };

            termBar.Controls.Add(new Label
            {
                Text = "Active term:",
                ForeColor = Color.FromArgb(148, 163, 184),
                Font = new Font("Segoe UI", 9.5f),
                AutoSize = true,
                Margin = new Padding(0, 6, 8, 0)
            });

            cmbTerm = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = new Font("Segoe UI", 10),
                Width = 170,
                Margin = new Padding(0, 2, 8, 0)
            };
            cmbTerm.SelectedIndexChanged += (s, e) =>
            {
                if (loadingTerms || cmbTerm.SelectedItem is not TermInfo t) return;
                DatabaseHelper.SetActiveTerm(t.Id);
                AppSession.SetActiveTerm(t.Id, t.Name);
            };
            termBar.Controls.Add(cmbTerm);

            btnNewTerm = new Button
            {
                Text = "+ Term",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(76, 30),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            btnNewTerm.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            btnNewTerm.Click += (s, e) => PromptNewTerm();
            termBar.Controls.Add(btnNewTerm);

            btnRenameTerm = new Button
            {
                Text = "Rename",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = Color.FromArgb(30, 41, 59),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(80, 30),
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 6, 0)
            };
            btnRenameTerm.FlatAppearance.BorderColor = Color.FromArgb(71, 85, 105);
            btnRenameTerm.Click += (s, e) => PromptRenameTerm();
            termBar.Controls.Add(btnRenameTerm);

            btnDeleteTerm = new Button
            {
                Text = "Delete",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(254, 202, 202),
                BackColor = Color.FromArgb(69, 10, 10),
                FlatStyle = FlatStyle.Flat,
                Size = new Size(74, 30),
                Cursor = Cursors.Hand,
                Margin = Padding.Empty
            };
            btnDeleteTerm.FlatAppearance.BorderColor = Color.FromArgb(153, 27, 27);
            btnDeleteTerm.Click += (s, e) => PromptDeleteTerm();
            termBar.Controls.Add(btnDeleteTerm);

            topBar.Controls.Add(termBar);
            ReloadTerms();

            // ========== SIDEBAR ==========
            sidebar = new Panel
            {
                Dock = DockStyle.Left,
                Width = 290,
                BackColor = Color.FromArgb(30, 41, 59)
            };
            this.Controls.Add(sidebar);

            int y = 30;
            btnDashboard = CreateNavButton("Dashboard", y); y += 58;
            btnStudents = CreateNavButton("Students", y); y += 58;
            btnAnswerKeys = CreateNavButton("Answer Key & Sheet Generator", y); y += 58;
            btnScanCheck = CreateNavButton("Scan & Check", y); y += 58;
            btnResults = CreateNavButton("Results", y); y += 58;
            btnAnalytics = CreateNavButton("Analytics", y); y += 58;
            btnSettings = CreateNavButton("Settings", y); y += 58;
            btnTutorial = CreateNavButton("Watch Tutorial", y); y += 80;

            btnLock = CreateNavButton("Lock Program", y);
            btnLock.BackColor = Color.FromArgb(127, 29, 29);
            btnLock.FlatAppearance.MouseOverBackColor = Color.FromArgb(153, 27, 27);

            SetActiveButton(btnDashboard);

            // ========== CONTENT AREA ==========
            contentPanel = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.FromArgb(245, 247, 250),
                Padding = new Padding(40)
            };
            this.Controls.Add(contentPanel);
            contentPanel.BringToFront();

            lblTitle = new Label
            {
                Text = "Dashboard",
                Font = new Font("Segoe UI", 28, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Location = new Point(40, 30)
            };
            contentPanel.Controls.Add(lblTitle);

            lblWelcome = new Label
            {
                Text = $"Welcome back, {teacherName}!",
                Font = new Font("Segoe UI", 14),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = true,
                Location = new Point(40, 80)
            };
            contentPanel.Controls.Add(lblWelcome);

            CreateActionCard("Scan Sheets", "Load and process answer sheets", 40, 150, Color.FromArgb(0, 200, 80), () => OpenModule(btnScanCheck, new ScanForm()));
            CreateActionCard("Answer Key & Sheets", "Set the answers and print answer sheets", 400, 150, Color.FromArgb(59, 130, 246), () => OpenModule(btnAnswerKeys, new AnswerKeyForm()));
            CreateActionCard("View Results", "See student scores", 40, 390, Color.FromArgb(139, 92, 246), () => OpenModule(btnResults, new ResultsForm()));
            CreateActionCard("Students", "Manage student records", 400, 390, Color.FromArgb(249, 115, 22), () => OpenModule(btnStudents, new StudentsForm()));

            btnDashboard.Click += (s, e) => { SetActiveButton(btnDashboard); ShowDashboard(); };
            btnStudents.Click += (s, e) => OpenModule(btnStudents, new StudentsForm());
            btnAnswerKeys.Click += (s, e) => OpenModule(btnAnswerKeys, new AnswerKeyForm());
            btnScanCheck.Click += (s, e) => OpenModule(btnScanCheck, new ScanForm());
            btnResults.Click += (s, e) => OpenModule(btnResults, new ResultsForm());
            btnAnalytics.Click += (s, e) => OpenModule(btnAnalytics, new AnalyticsForm());
            btnSettings.Click += (s, e) => OpenModule(btnSettings, new GradingForm());
            btnTutorial.Click += (s, e) =>
            {
                using var tutorial = new OnboardingForm(AppSession.TeacherEmail, replay: true);
                tutorial.ShowDialog(this);
            };
            btnLock.Click += (s, e) =>
            {
                if (MessageBox.Show("Lock the program?", "Confirm", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                {
                    LockRequested = true;
                    this.Close();
                }
            };
        }

        private void ReloadTerms(int? selectId = null)
        {
            loadingTerms = true;
            var terms = DatabaseHelper.GetTerms();
            cmbTerm.Items.Clear();
            foreach (var t in terms) cmbTerm.Items.Add(t);

            var active = terms.FirstOrDefault(t => t.Id == (selectId ?? AppSession.ActiveTermId))
                      ?? terms.FirstOrDefault(t => t.IsActive)
                      ?? terms.FirstOrDefault();
            if (active != null)
            {
                cmbTerm.SelectedItem = active;
                AppSession.SetActiveTerm(active.Id, active.Name);
            }

            btnRenameTerm.Enabled = terms.Count > 0;
            btnDeleteTerm.Enabled = terms.Count > 1;
            loadingTerms = false;
        }

        private void PromptNewTerm()
        {
            using var dlg = new Form
            {
                Text = "New term",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 10)
            };

            var txtName = new TextBox { PlaceholderText = "e.g. Term 2, Midterm, Q2" };
            var txtYear = new TextBox { PlaceholderText = "e.g. 2026-2027 (optional)" };
            var ok = new Button();
            var cancel = new Button();
            UiHelper.StyleButton(ok, "Create term", primary: true);
            UiHelper.StyleButton(cancel, "Cancel");

            ok.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text))
                {
                    MessageBox.Show(dlg, "Enter a term name.");
                    return;
                }
                dlg.DialogResult = DialogResult.OK;
            };
            cancel.Click += (s, e) => dlg.DialogResult = DialogResult.Cancel;

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(20)
            };
            panel.Controls.Add(UiHelper.Field("Term name", txtName, UiHelper.Px(dlg, 280)));
            panel.Controls.Add(UiHelper.Field("School year (optional)", txtYear, UiHelper.Px(dlg, 280)));
            var row = UiHelper.Row(ok, cancel);
            row.Margin = new Padding(0, 12, 0, 0);
            panel.Controls.Add(row);
            dlg.Controls.Add(panel);

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                int newId = DatabaseHelper.CreateTerm(txtName.Text.Trim(), txtYear.Text.Trim(), setActive: true);
                ReloadTerms(newId);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not create term:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PromptRenameTerm()
        {
            if (cmbTerm.SelectedItem is not TermInfo current) return;

            using var dlg = new Form
            {
                Text = "Rename term",
                StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false,
                MinimizeBox = false,
                ShowInTaskbar = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                BackColor = Color.White,
                Font = new Font("Segoe UI", 10)
            };

            var txtName = new TextBox { Text = current.Name };
            var txtYear = new TextBox { Text = current.SchoolYear };
            var ok = new Button();
            var cancel = new Button();
            UiHelper.StyleButton(ok, "Save", primary: true);
            UiHelper.StyleButton(cancel, "Cancel");

            ok.Click += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(txtName.Text))
                {
                    MessageBox.Show(dlg, "Enter a term name.");
                    return;
                }
                dlg.DialogResult = DialogResult.OK;
            };
            cancel.Click += (s, e) => dlg.DialogResult = DialogResult.Cancel;

            var panel = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Padding = new Padding(20)
            };
            panel.Controls.Add(UiHelper.Field("Term name", txtName, UiHelper.Px(dlg, 280)));
            panel.Controls.Add(UiHelper.Field("School year (optional)", txtYear, UiHelper.Px(dlg, 280)));
            var row = UiHelper.Row(ok, cancel);
            row.Margin = new Padding(0, 12, 0, 0);
            panel.Controls.Add(row);
            dlg.Controls.Add(panel);

            if (dlg.ShowDialog(this) != DialogResult.OK) return;

            try
            {
                DatabaseHelper.RenameTerm(current.Id, txtName.Text.Trim(), txtYear.Text.Trim());
                ReloadTerms(current.Id);
                var updated = DatabaseHelper.GetTerms().FirstOrDefault(t => t.Id == current.Id);
                if (updated != null && AppSession.ActiveTermId == updated.Id)
                    AppSession.SetActiveTerm(updated.Id, updated.Name);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not rename term:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void PromptDeleteTerm()
        {
            if (cmbTerm.SelectedItem is not TermInfo current) return;

            var terms = DatabaseHelper.GetTerms();
            if (terms.Count <= 1)
            {
                MessageBox.Show(this, "You need at least one term.", "Delete term",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            int examCount = DatabaseHelper.GetTermExamCount(current.Id);
            int? targetId = null;

            if (examCount > 0)
            {
                var others = terms.Where(t => t.Id != current.Id).ToList();
                using var pickDlg = new Form
                {
                    Text = "Move exams before deleting",
                    StartPosition = FormStartPosition.CenterParent,
                    FormBorderStyle = FormBorderStyle.FixedDialog,
                    MaximizeBox = false,
                    MinimizeBox = false,
                    ShowInTaskbar = false,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    BackColor = Color.White,
                    Font = new Font("Segoe UI", 10)
                };

                var cmbTarget = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                foreach (var t in others) cmbTarget.Items.Add(t);
                cmbTarget.SelectedIndex = 0;

                var ok = new Button();
                var cancel = new Button();
                UiHelper.StyleButton(ok, "Move & delete", primary: true);
                UiHelper.StyleButton(cancel, "Cancel");
                ok.Click += (s, e) => pickDlg.DialogResult = DialogResult.OK;
                cancel.Click += (s, e) => pickDlg.DialogResult = DialogResult.Cancel;

                var panel = new FlowLayoutPanel
                {
                    Dock = DockStyle.Fill,
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    FlowDirection = FlowDirection.TopDown,
                    WrapContents = false,
                    Padding = new Padding(20)
                };
                panel.Controls.Add(new Label
                {
                    Text = $"\"{current.Name}\" has {examCount} exam(s). Move them to:",
                    AutoSize = true,
                    Margin = new Padding(0, 0, 0, 8)
                });
                panel.Controls.Add(cmbTarget);
                cmbTarget.Width = UiHelper.Px(pickDlg, 280);
                var row = UiHelper.Row(ok, cancel);
                row.Margin = new Padding(0, 12, 0, 0);
                panel.Controls.Add(row);
                pickDlg.Controls.Add(panel);

                if (pickDlg.ShowDialog(this) != DialogResult.OK || cmbTarget.SelectedItem is not TermInfo target)
                    return;
                targetId = target.Id;
            }
            else
            {
                var ans = MessageBox.Show(this,
                    $"Delete \"{current.Name}\"?",
                    "Delete term", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                if (ans != DialogResult.Yes) return;
            }

            try
            {
                int nextActiveId = DatabaseHelper.DeleteTerm(current.Id, targetId);
                var remaining = DatabaseHelper.GetTerms();
                var nextActive = remaining.FirstOrDefault(t => t.Id == nextActiveId) ?? remaining.First();
                AppSession.SetActiveTerm(nextActive.Id, nextActive.Name);
                ReloadTerms(nextActive.Id);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Could not delete term:\n" + ex.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private Button CreateNavButton(string text, int y)
        {
            var btn = new Button
            {
                Text = "   " + text,
                Size = new Size(270, 48),
                Location = new Point(10, y),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 12),
                ForeColor = Color.FromArgb(203, 213, 225),
                BackColor = Color.Transparent,
                TextAlign = ContentAlignment.MiddleLeft,
                UseMnemonic = false,
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            btn.FlatAppearance.MouseOverBackColor = Color.FromArgb(51, 65, 85);
            sidebar.Controls.Add(btn);
            return btn;
        }

        private void SetActiveButton(Button active)
        {
            foreach (Control c in sidebar.Controls)
            {
                if (c is Button b && b != btnLock)
                {
                    b.BackColor = Color.Transparent;
                    b.ForeColor = Color.FromArgb(203, 213, 225);
                }
            }
            active.BackColor = Color.FromArgb(0, 200, 80);
            active.ForeColor = Color.White;
        }

        private void CreateActionCard(string title, string subtitle, int x, int y, Color accent, Action onOpen)
        {
            Panel card = new Panel
            {
                Size = new Size(340, 210),
                Location = new Point(x, y),
                BackColor = Color.White
            };

            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = RoundedRect(card.ClientRectangle, 16))
                {
                    card.Region = new Region(path);
                }
            };

            Panel accentBar = new Panel
            {
                Size = new Size(340, 6),
                Location = new Point(0, 0),
                BackColor = accent
            };
            card.Controls.Add(accentBar);

            Label lblCardTitle = new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 16, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                AutoSize = true,
                Location = new Point(24, 30)
            };
            card.Controls.Add(lblCardTitle);

            Label lblCardSub = new Label
            {
                Text = subtitle,
                Font = new Font("Segoe UI", 11),
                ForeColor = Color.FromArgb(100, 116, 139),
                AutoSize = false,
                Size = new Size(290, 50),
                Location = new Point(24, 70)
            };
            card.Controls.Add(lblCardSub);

            Button btnOpen = new Button
            {
                Text = "Open →",
                Size = new Size(110, 38),
                Location = new Point(24, 145),
                FlatStyle = FlatStyle.Flat,
                BackColor = accent,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnOpen.FlatAppearance.BorderSize = 0;
            btnOpen.Click += (s, e) => onOpen();
            card.Controls.Add(btnOpen);

            contentPanel.Controls.Add(card);
        }

        private void OpenModule(Button nav, Form form)
        {
            SetActiveButton(nav);
            Hide();
            try
            {
                using (form)
                    form.ShowDialog();
            }
            finally
            {
                ReloadTerms(AppSession.ActiveTermId);
                Show();
                Activate();
                SetActiveButton(btnDashboard);
            }
        }

        private void ShowDashboard()
        {
            lblTitle.Text = "Dashboard";
        }

        private GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int d = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }
}
