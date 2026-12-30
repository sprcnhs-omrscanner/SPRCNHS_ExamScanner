using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using OMR_Form.Services;

namespace OMR_Form
{
    /// <summary>
    /// The Students module: Drive-style folder cards (4, 6 or 8 per row), search + grade/section/AY filters,
    /// and a panel on the right that shows the add form or the selected student's profile, scans and grades.
    /// </summary>
    internal sealed class StudentsForm : Form
    {
        private readonly TextBox txtSearch = new() { PlaceholderText = "Name or LRN..." };
        private readonly ComboBox cmbGradeFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbSectionFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbYearFilter = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Button btnAdd = new();
        private readonly Label lblCount = new();
        private readonly CardGridPanel cards = new();
        private readonly Label lblNoCards = new();
        private readonly Panel rightHost = new();
        private readonly Label lblEmptyRight = new();
        private readonly StudentDetailPanel detail = new();
        private readonly AddStudentPanel addPanel = new();
        private readonly ContextMenuStrip cardMenu = new();
        private readonly List<RadioButton> segments = new();

        private const string AllGrades = "All grade levels";
        private const string AllSections = "All sections";
        private const string AllYears = "All academic years";

        private List<Student> students = new();
        private int selectedId;
        private bool filling;

        public StudentsForm()
        {
            Icon = AssetLoader.AppIcon;
            Text = "School OMR - Students";
            WindowState = FormWindowState.Maximized;
            MinimumSize = new Size(UiHelper.Px(this, 1000), UiHelper.Px(this, 640));
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Segoe UI", 10);
            UiHelper.FitToScreen(this);

            // ---------- header: title, search, filters, cards-per-row, Add ----------
            var title = new Label { Text = "Students", AutoSize = true, Font = new Font("Segoe UI", 20, FontStyle.Bold), Margin = new Padding(0) };
            lblCount.AutoSize = true;
            lblCount.ForeColor = Color.FromArgb(95, 99, 104);
            lblCount.Margin = new Padding(14, 18, 0, 0);

            var seg4 = MakeSegment("4", 4);
            var seg6 = MakeSegment("6", 6);
            var seg8 = MakeSegment("8", 8);
            var segRow = UiHelper.Row(seg4, seg6, seg8);

            UiHelper.StyleButton(btnAdd, "+  Add student", primary: true);
            btnAdd.Font = new Font(Font, FontStyle.Bold);
            btnAdd.Click += (s, e) => ShowAdd();

            var toolbar = UiHelper.Row(
                UiHelper.Field("Search", txtSearch, UiHelper.Px(this, 220)),
                UiHelper.Field("Grade level", cmbGradeFilter, UiHelper.Px(this, 150)),
                UiHelper.Field("Section", cmbSectionFilter, UiHelper.Px(this, 140)),
                UiHelper.Field("Academic year", cmbYearFilter, UiHelper.Px(this, 150)),
                UiHelper.Field("Cards per row", segRow, 0),
                UiHelper.Field(" ", btnAdd, 0));
            toolbar.Margin = new Padding(0, 6, 0, 0);

            var header = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                BackColor = Color.White,
                Padding = new Padding(22, 12, 22, 12)
            };
            header.Controls.Add(UiHelper.Row(title, lblCount));
            header.Controls.Add(toolbar);

            txtSearch.TextChanged += (s, e) => RebuildCards();
            cmbGradeFilter.SelectedIndexChanged += (s, e) => { if (!filling) RebuildCards(); };
            cmbSectionFilter.SelectedIndexChanged += (s, e) => { if (!filling) RebuildCards(); };
            cmbYearFilter.SelectedIndexChanged += (s, e) => { if (!filling) RebuildCards(); };

            // ---------- left: the cards ----------
            lblNoCards.Dock = DockStyle.Fill;
            lblNoCards.TextAlign = ContentAlignment.MiddleCenter;
            lblNoCards.ForeColor = Color.FromArgb(95, 99, 104);
            lblNoCards.BackColor = Color.White;
            lblNoCards.Padding = new Padding(30);
            lblNoCards.Visible = false;

            cards.Dock = DockStyle.Fill;

            var cardsHost = new Panel { Dock = DockStyle.Fill, BackColor = Color.White };
            cardsHost.Controls.Add(cards);
            cardsHost.Controls.Add(lblNoCards);
            lblNoCards.BringToFront();

            // ---------- right: add / profile ----------
            lblEmptyRight.Dock = DockStyle.Fill;
            lblEmptyRight.TextAlign = ContentAlignment.MiddleCenter;
            lblEmptyRight.ForeColor = Color.FromArgb(95, 99, 104);
            lblEmptyRight.Padding = new Padding(30);
            lblEmptyRight.Text = "Select a student to see their profile, scan sheets and grades," + Environment.NewLine +
                                 "or press \"+ Add student\".";

            rightHost.Dock = DockStyle.Fill;
            rightHost.BackColor = Color.White;
            rightHost.Controls.Add(lblEmptyRight);
            rightHost.Controls.Add(detail);
            rightHost.Controls.Add(addPanel);
            detail.Visible = false;
            addPanel.Visible = false;

            detail.ProfileSaved += () => { students = DatabaseHelper.GetStudents(); RebuildFilters(); RebuildCards(); };
            detail.Deleted += () => { selectedId = 0; ShowRight(lblEmptyRight); LoadStudents(); };

            addPanel.StudentAdded += id =>
            {
                LoadStudents();
                var added = students.FirstOrDefault(x => x.Id == id);
                if (added != null) SelectStudent(added, scrollTo: true);
            };
            addPanel.StudentAddedKeepOpen += LoadStudents;
            addPanel.Cancelled += () => ShowRight(lblEmptyRight);

            // ---------- context menu on a card ----------
            var miOpen = new ToolStripMenuItem("Open profile");
            var miDelete = new ToolStripMenuItem("Delete student...");
            miOpen.Click += (s, e) => { if (cardMenu.SourceControl is StudentCard c) SelectStudent(c.Student, false); };
            miDelete.Click += (s, e) => { if (cardMenu.SourceControl is StudentCard c) DeleteFromMenu(c.Student); };
            cardMenu.Items.AddRange(new ToolStripItem[] { miOpen, miDelete });

            // ---------- split: cards | panel ----------
            var split = new SplitContainer
            {
                Dock = DockStyle.Fill,
                Orientation = Orientation.Vertical,
                FixedPanel = FixedPanel.Panel2,
                BackColor = Color.FromArgb(225, 229, 235)
            };
            split.Panel1.Controls.Add(cardsHost);
            split.Panel2.Controls.Add(rightHost);

            Shown += (s, e) =>
            {
                int usable = split.ClientSize.Width - split.SplitterWidth;
                if (usable <= 0) return;

                int right = Math.Clamp((int)(usable * 0.42), UiHelper.Px(this, 560), UiHelper.Px(this, 780));
                int panel1Min = Math.Min(UiHelper.Px(this, 420), usable / 2);
                int panel2Min = Math.Min(UiHelper.Px(this, 480), usable - panel1Min);
                split.Panel1MinSize = panel1Min;
                split.Panel2MinSize = panel2Min;

                int distance = Math.Clamp(usable - right, panel1Min, Math.Max(panel1Min, usable - panel2Min));
                split.SplitterDistance = distance;
                cards.LayoutCards();
            };

            Controls.Add(split);
            Controls.Add(header);

            int perRow = int.TryParse(DatabaseHelper.GetSetting(DatabaseHelper.SettingCardsPerRow, "6"), out int saved) ? saved : 6;
            if (perRow != 4 && perRow != 8) perRow = 6;
            segments.First(r => (int)r.Tag! == perRow).Checked = true;
            cards.Columns = perRow;

            ShowRight(lblEmptyRight);
            LoadStudents();
        }

        private static string GetActiveTermSchoolYear()
        {
            var terms = DatabaseHelper.GetTerms();
            var active = terms.FirstOrDefault(t => t.Id == AppSession.ActiveTermId)
                      ?? terms.FirstOrDefault(t => t.IsActive);
            return active?.SchoolYear ?? "";
        }

        /// Call this from StudentDetailPanel's Term dropdown SelectedIndexChanged so selecting a term
        /// automatically persists it as the active term for exams/scans/grades.
        public static void PersistSelectedTerm(TermInfo term)
        {
            DatabaseHelper.SetActiveTerm(term.Id);
            AppSession.SetActiveTerm(term.Id, term.Name);
        }

        private RadioButton MakeSegment(string text, int value)
        {
            var rb = new RadioButton
            {
                Appearance = Appearance.Button,
                Text = text,
                Tag = value,
                AutoSize = true,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Padding = new Padding(14, 3, 14, 3),
                Margin = Padding.Empty,
                BackColor = Color.White,
                Cursor = Cursors.Hand
            };
            rb.FlatAppearance.CheckedBackColor = Color.FromArgb(232, 240, 254);
            rb.FlatAppearance.BorderColor = Color.FromArgb(200, 205, 215);
            rb.CheckedChanged += (s, e) =>
            {
                if (!rb.Checked) return;
                int n = (int)rb.Tag!;
                cards.Columns = n;
                DatabaseHelper.SetSetting(DatabaseHelper.SettingCardsPerRow, n.ToString());
            };
            segments.Add(rb);
            return rb;
        }

        private void LoadStudents()
        {
            students = DatabaseHelper.GetStudents();
            RebuildFilters();
            RebuildCards();
        }

        private void RebuildFilters()
        {
            filling = true;
            string curGrade = cmbGradeFilter.SelectedItem as string ?? AllGrades;
            string curSection = cmbSectionFilter.SelectedItem as string ?? AllSections;
            string curYear = cmbYearFilter.SelectedItem as string ?? AllYears;

            cmbGradeFilter.Items.Clear();
            cmbGradeFilter.Items.Add(AllGrades);
            foreach (string g in StudentFieldsControl.GradeLevels.Where(g => students.Any(s => s.GradeLevel == g)))
                cmbGradeFilter.Items.Add(g);
            cmbGradeFilter.SelectedItem = cmbGradeFilter.Items.Contains(curGrade) ? curGrade : AllGrades;

            cmbSectionFilter.Items.Clear();
            cmbSectionFilter.Items.Add(AllSections);
            foreach (string sec in students.Select(s => s.Section).Where(s => s.Length > 0)
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(s => s, StringComparer.OrdinalIgnoreCase))
                cmbSectionFilter.Items.Add(sec);
            cmbSectionFilter.SelectedItem = cmbSectionFilter.Items.Contains(curSection) ? curSection : AllSections;

            cmbYearFilter.Items.Clear();
            cmbYearFilter.Items.Add(AllYears);
            foreach (string ay in students.Select(s => s.AcademicYear).Where(ay => ay.Length > 0)
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(ay => ay, StringComparer.OrdinalIgnoreCase))
                cmbYearFilter.Items.Add(ay);
            cmbYearFilter.SelectedItem = cmbYearFilter.Items.Contains(curYear) ? curYear : AllYears;

            filling = false;
        }

        private void RebuildCards()
        {
            string query = txtSearch.Text.Trim();
            string grade = cmbGradeFilter.SelectedItem as string ?? AllGrades;
            string section = cmbSectionFilter.SelectedItem as string ?? AllSections;
            string year = cmbYearFilter.SelectedItem as string ?? AllYears;

            var visible = students.Where(s =>
                    (query.Length == 0 ||
                     s.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                     s.Lrn.Contains(query, StringComparison.OrdinalIgnoreCase)) &&
                    (grade == AllGrades || s.GradeLevel == grade) &&
                    (section == AllSections || string.Equals(s.Section, section, StringComparison.OrdinalIgnoreCase)) &&
                    (year == AllYears || string.Equals(s.AcademicYear, year, StringComparison.OrdinalIgnoreCase)))
                .ToList();

            var newCards = new List<StudentCard>();
            foreach (var s in visible)
            {
                var card = new StudentCard(s) { Selected = s.Id == selectedId, ContextMenuStrip = cardMenu };
                card.MouseDown += Card_MouseDown;
                newCards.Add(card);
            }
            cards.SetCards(newCards);

            lblCount.Text = visible.Count == students.Count
                ? $"{students.Count} student(s)"
                : $"Showing {visible.Count} of {students.Count}";

            lblNoCards.Visible = visible.Count == 0;
            lblNoCards.Text = students.Count == 0
                ? "No students yet." + Environment.NewLine + "Press \"+ Add student\" to add your first one."
                : "No students match your search or filters.";
        }

        private void Card_MouseDown(object? sender, MouseEventArgs e)
        {
            if (sender is StudentCard c && (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right))
                SelectStudent(c.Student, scrollTo: false);
        }

        private void SelectStudent(Student s, bool scrollTo)
        {
            selectedId = s.Id;
            foreach (var c in cards.Cards)
                c.Selected = c.Student.Id == s.Id;

            detail.ShowStudent(s, DatabaseHelper.GetStudentSections());
            ShowRight(detail);

            if (scrollTo)
            {
                var card = cards.Cards.FirstOrDefault(c => c.Student.Id == s.Id);
                if (card != null) cards.ScrollTo(card);
            }
        }

        private void ShowAdd()
        {
            selectedId = 0;
            foreach (var c in cards.Cards) c.Selected = false;

            addPanel.Prepare(DatabaseHelper.GetStudentSections());
            addPanel.Reset();
            addPanel.SetDefaultAcademicYear(GetActiveTermSchoolYear());
            ShowRight(addPanel);
            addPanel.FocusName();
        }

        private void ShowRight(Control visible)
        {
            lblEmptyRight.Visible = visible == lblEmptyRight;
            detail.Visible = visible == detail;
            addPanel.Visible = visible == addPanel;
            visible.BringToFront();
        }

        private void DeleteFromMenu(Student s)
        {
            if (!StudentDetailPanel.ConfirmDelete(this, s)) return;
            DatabaseHelper.DeleteStudent(s.Id);
            if (selectedId == s.Id)
            {
                selectedId = 0;
                ShowRight(lblEmptyRight);
            }
            LoadStudents();
        }
    }
}
