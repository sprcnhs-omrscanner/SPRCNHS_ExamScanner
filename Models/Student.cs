using System;
using System.Collections.Generic;
using System.Linq;

namespace OMR_Form
{
    public sealed record Student(int Id, string Lrn, string LastName, string FirstName, string MiddleInitial,
                                 string GradeLevel, string Section, string Gender, string AcademicYear = "")
    {
        /// Shown everywhere: "Dela Cruz, Juan C."  (Last, First M.I.)  -- change the look in FormatName below.
        public string Name => FormatName(LastName, FirstName, MiddleInitial);

        public static string FormatName(string last, string first, string middleInitial)
        {
            string l = last.Trim();
            string f = first.Trim();
            string m = middleInitial.Trim().TrimEnd('.');
            string given = m.Length > 0 ? (f + " " + m.Substring(0, 1).ToUpperInvariant() + ".").Trim() : f;
            if (l.Length == 0) return given;
            if (given.Length == 0) return l;
            return l + ", " + given;
        }
    }

    /// One exam as seen from one student's grade panel.
    public sealed record StudentGradeRow(
        int ExamId, string ExamTitle, int ItemCount,
        double? ScannedScore, double? Grade, string Source,
        string Component = "", bool IsManual = false, int TermId = 1, string TermName = "Term 1");
}
