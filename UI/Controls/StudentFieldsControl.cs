using System.Text.RegularExpressions;

namespace OMR_Form
{
    /// <summary>
    /// The student profile fields, shared by the "Add a student" panel and the profile editor.
    /// Each field has a caption on top and a short hint underneath, so nobody has to guess what to type.
    /// The name is split into Last name, First name and Middle initial (M.I.).
    /// </summary>
    internal sealed class StudentFieldsControl : UserControl
    {
        /// Philippine LRNs are 12 digits. Change this one number if your school uses another ID length.
        public const int LrnLength = 12;

        public static readonly string[] GradeLevels = BuildGradeLevels();

        public static readonly string[] SuggestedAcademicYears =
        {
            "2024-2025",
            "2025-2026",
            "2026-2027",
            "2027-2028",
            "2028-2029"
        };

        private readonly TextBox txtLast = new() { PlaceholderText = "e.g. Dela Cruz", MaxLength = 60 };
        private readonly TextBox txtFirst = new() { PlaceholderText = "e.g. Juan", MaxLength = 60 };
        private readonly TextBox txtMi = new() { PlaceholderText = "C", MaxLength = 2 };
        private readonly TextBox txtLrn = new() { PlaceholderText = "e.g. 123456789012", MaxLength = 20 };
        private readonly ComboBox cmbGrade = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ComboBox cmbSection = new() { DropDownStyle = ComboBoxStyle.DropDown };
        private readonly ComboBox cmbAcademicYear = new() { DropDownStyle = ComboBoxStyle.DropDown, MaxLength = 20 };
        private readonly ComboBox cmbGender = new() { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly Label lblError = new();

        /// Raised when the user presses Enter in a text box.
        public event Action? SubmitRequested;

        public StudentFieldsControl()
        {
            Dock = DockStyle.Fill;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            cmbGrade.Items.AddRange(GradeLevels);
            cmbGender.Items.AddRange(new object[] { "Male", "Female" });
            cmbSection.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            cmbSection.AutoCompleteSource = AutoCompleteSource.ListItems;

            cmbAcademicYear.Items.AddRange(SuggestedAcademicYears.Cast<object>().ToArray());
            cmbAcademicYear.AutoCompleteMode = AutoCompleteMode.SuggestAppend;
            cmbAcademicYear.AutoCompleteSource = AutoCompleteSource.ListItems;

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            AddField(table, "Last name *", txtLast, "Family name, e.g. Dela Cruz.", fill: true);
            AddField(table, "First name *", txtFirst, "Given name, e.g. Juan.", fill: true);
            AddField(table, "Middle initial (M.I.)", txtMi, "One letter, optional.", fill: false);
            AddField(table, "LRN", txtLrn, $"{LrnLength} digits. Needed to match scanned sheets to this student.", fill: true);
            AddField(table, "Grade level *", cmbGrade, "Choose one from the list.", fill: true);
            AddField(table, "Section", cmbSection, "Pick an existing section, or type a new one.", fill: true);
            AddField(table, "Academic year", cmbAcademicYear, "Cohort/school year (e.g. 2026-2027) so terms don't get mixed up.", fill: true);
            AddField(table, "Gender", cmbGender, "Optional.", fill: true);

            lblError.AutoSize = true;
            lblError.ForeColor = Color.FromArgb(197, 34, 31);
            lblError.Margin = new Padding(0, 10, 0, 0);
            UiHelper.AddRow(table, lblError);

            Controls.Add(table);

            foreach (var tb in new[] { txtLast, txtFirst, txtMi, txtLrn })
            {
                tb.TextChanged += (s, e) => lblError.Text = "";
                tb.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter)
                    {
                        e.SuppressKeyPress = true;
                        SubmitRequested?.Invoke();
                    }
                };
            }
            cmbAcademicYear.TextChanged += (s, e) => lblError.Text = "";
            cmbGrade.SelectedIndexChanged += (s, e) => lblError.Text = "";
        }

        private static string[] BuildGradeLevels()
        {
            var list = new List<string> { "Kindergarten" };
            for (int i = 1; i <= 12; i++) list.Add("Grade " + i);
            return list.ToArray();
        }

        private void AddField(TableLayoutPanel table, string caption, Control input, string hint, bool fill)
        {
            var cap = new Label
            {
                Text = caption,
                AutoSize = true,
                Font = new Font(Font, FontStyle.Bold),
                Margin = new Padding(0, 12, 0, 3)
            };
            if (fill)
            {
                input.Dock = DockStyle.Fill;
            }
            else
            {
                input.Dock = DockStyle.None;
                input.Anchor = AnchorStyles.Left | AnchorStyles.Top;
                input.Width = UiHelper.Px(this, 70);
            }
            input.Margin = Padding.Empty;

            var help = new Label
            {
                Text = hint,
                AutoSize = true,
                ForeColor = Color.FromArgb(110, 118, 130),
                Font = new Font(Font.FontFamily, Font.Size - 1f),
                Margin = new Padding(0, 3, 0, 0)
            };
            UiHelper.AddRow(table, cap);
            UiHelper.AddRow(table, input);
            UiHelper.AddRow(table, help);
        }

        // ---------- public API ----------

        public void SetSections(IEnumerable<string> sections)
        {
            string current = cmbSection.Text;
            cmbSection.Items.Clear();
            cmbSection.Items.AddRange(sections.Cast<object>().ToArray());
            cmbSection.Text = current;
        }

        public void SetDefaultAcademicYear(string academicYear)
        {
            if (string.IsNullOrWhiteSpace(cmbAcademicYear.Text))
                cmbAcademicYear.Text = academicYear.Trim();
        }

        public void FocusName() => txtLast.Focus();

        public void ShowError(string message) => lblError.Text = message;

        public void Clear(bool keepClass, string defaultAcademicYear = "")
        {
            txtLast.Clear();
            txtFirst.Clear();
            txtMi.Clear();
            txtLrn.Clear();
            cmbGender.SelectedIndex = -1;
            if (!keepClass)
            {
                cmbGrade.SelectedIndex = -1;
                cmbSection.Text = "";
                cmbAcademicYear.Text = defaultAcademicYear.Trim();
            }
            else if (string.IsNullOrWhiteSpace(cmbAcademicYear.Text) && !string.IsNullOrWhiteSpace(defaultAcademicYear))
            {
                cmbAcademicYear.Text = defaultAcademicYear.Trim();
            }
            lblError.Text = "";
        }

        public void Load(Student s)
        {
            txtLast.Text = s.LastName;
            txtFirst.Text = s.FirstName;
            txtMi.Text = s.MiddleInitial;
            txtLrn.Text = s.Lrn;
            cmbGrade.SelectedIndex = Array.IndexOf(GradeLevels, s.GradeLevel);
            cmbSection.Text = s.Section;
            cmbAcademicYear.Text = s.AcademicYear;
            cmbGender.SelectedIndex = cmbGender.Items.IndexOf(s.Gender);
            lblError.Text = "";
        }

        /// Checks the inputs. On a problem it shows a red message and returns null.
        /// studentId = 0 when adding, or the student's own Id when editing (so their own LRN isn't "a duplicate").
        public Student? Read(int studentId)
        {
            string last = Regex.Replace(txtLast.Text.Trim(), @"\s+", " ");
            string first = Regex.Replace(txtFirst.Text.Trim(), @"\s+", " ");
            string mi = txtMi.Text.Trim().TrimEnd('.').Trim();
            string lrn = txtLrn.Text.Trim();
            string section = cmbSection.Text.Trim();
            string academicYear = Regex.Replace(cmbAcademicYear.Text.Trim(), @"\s+", " ");
            var problems = new List<string>();

            if (last.Length == 0)
                problems.Add("Enter the student's last name.");
            if (first.Length == 0)
                problems.Add("Enter the student's first name.");

            if (mi.Length > 0)
            {
                if (mi.Length > 1 || !char.IsLetter(mi[0]))
                    problems.Add("The middle initial is a single letter (for example C).");
                else
                    mi = mi.ToUpperInvariant();
            }

            if (lrn.Length > 0)
            {
                if (!lrn.All(char.IsAsciiDigit))
                    problems.Add("The LRN should contain numbers only.");
                else if (lrn.Length != LrnLength)
                    problems.Add($"The LRN must be {LrnLength} digits (you typed {lrn.Length}).");
                else if (DatabaseHelper.LrnInUse(lrn, studentId))
                    problems.Add("Another student already has this LRN.");
            }

            if (cmbGrade.SelectedIndex < 0)
                problems.Add("Choose a grade level.");

            if (problems.Count > 0)
            {
                lblError.Text = "Please fix:" + Environment.NewLine +
                                string.Join(Environment.NewLine, problems.Select(p => "  \u2022 " + p));
                return null;
            }

            lblError.Text = "";
            return new Student(studentId, lrn, last, first, mi, (string)cmbGrade.SelectedItem!, section,
                               cmbGender.SelectedItem as string ?? "", academicYear);
        }
    }
}
