namespace OMR_Form.Services
{
    /// Who is logged in right now, and which academic term is active for new exams/scans.
    public static class AppSession
    {
        public static string TeacherEmail { get; set; } = "";
        public static int ActiveTermId { get; private set; } = 1;
        public static string ActiveTermName { get; private set; } = "Term 1";

        public static event Action? ActiveTermChanged;

        public static void SetActiveTerm(int termId, string termName)
        {
            ActiveTermId = termId;
            ActiveTermName = termName;
            ActiveTermChanged?.Invoke();
        }
    }
}
