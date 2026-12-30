namespace OMR_Form
{
    /// <summary>
    /// The "Add a student" panel: plain instructions, the fields, and two save buttons.
    /// "Save & Add Another" keeps the grade and section, so a whole class can be typed in quickly.
    /// </summary>
    internal sealed class AddStudentPanel : SmoothUserControl
    {
        private readonly StudentFieldsControl fields = new();
        private readonly Label lblBanner = new();
        private readonly Button btnSave = new();
        private readonly Button btnSaveAnother = new();
        private readonly Button btnCancel = new();

        private string defaultAcademicYear = "";

        /// Saved and finished: the new student's Id.
        public event Action<int>? StudentAdded;
        /// Saved, panel stays open for the next student.
        public event Action? StudentAddedKeepOpen;
        public event Action? Cancelled;

        public AddStudentPanel()
        {
            BackColor = Color.White;
            Dock = DockStyle.Fill;
            AutoScroll = true;

            var table = new TableLayoutPanel
            {
                Dock = DockStyle.Top,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink,
                ColumnCount = 1,
                Padding = new Padding(20, 18, 20, 18)
            };
            table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));

            var title = new Label
            {
                Text = "Add a student",
                AutoSize = true,
                Font = new Font("Segoe UI", 15f, FontStyle.Bold),
                Margin = new Padding(0, 0, 0, 6)
            };
            UiHelper.AddRow(table, title);

            var how = new Label
            {
                Text = "Fill in the details below, then press Save." + Environment.NewLine +
                       "Fields marked * are required. To add a whole class, use \"Save & Add Another\".",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 58),
                ForeColor = Color.FromArgb(95, 99, 104)
            };
            UiHelper.AddRow(table, how);

            UiHelper.AddRow(table, fields);

            lblBanner.AutoSize = true;
            lblBanner.ForeColor = Color.FromArgb(24, 128, 56);
            lblBanner.Margin = new Padding(0, 10, 0, 0);
            UiHelper.AddRow(table, lblBanner);

            UiHelper.StyleButton(btnSave, "Save Student", primary: true);
            UiHelper.StyleButton(btnSaveAnother, "Save & Add Another");
            UiHelper.StyleButton(btnCancel, "Cancel");
            btnSave.Click += (s, e) => Save(addAnother: false);
            btnSaveAnother.Click += (s, e) => Save(addAnother: true);
            btnCancel.Click += (s, e) => Cancelled?.Invoke();
            var buttons = UiHelper.Row(btnSave, btnSaveAnother, btnCancel);
            buttons.Margin = new Padding(0, 12, 0, 0);
            UiHelper.AddRow(table, buttons);

            fields.SubmitRequested += () => Save(addAnother: false);

            Controls.Add(table);
        }

        public void Prepare(IEnumerable<string> sections) => fields.SetSections(sections);

        public void SetDefaultAcademicYear(string academicYear)
        {
            defaultAcademicYear = academicYear?.Trim() ?? "";
            fields.SetDefaultAcademicYear(defaultAcademicYear);
        }

        public void Reset()
        {
            fields.Clear(keepClass: false, defaultAcademicYear);
            lblBanner.Text = "";
        }

        public void FocusName() => fields.FocusName();

        private void Save(bool addAnother)
        {
            Student? s = fields.Read(0);
            if (s == null)
            {
                lblBanner.Text = "";
                return;
            }

            try
            {
                int id = DatabaseHelper.AddStudent(s);
                if (addAnother)
                {
                    lblBanner.Text = $"\u2713 {s.Name} was added. Enter the next student below.";
                    fields.Clear(keepClass: true, defaultAcademicYear);
                    fields.FocusName();
                    StudentAddedKeepOpen?.Invoke();
                }
                else
                {
                    Reset();
                    StudentAdded?.Invoke(id);
                }
            }
            catch (Exception ex)
            {
                fields.ShowError("Could not save this student:" + Environment.NewLine + ex.Message);
            }
        }
    }
}
