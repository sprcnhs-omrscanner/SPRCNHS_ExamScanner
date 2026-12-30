using System;
using System.Collections.Generic;
using System.Linq;

namespace OMR_Form
{
    public sealed record SchemeComponent(string Name, double Weight);

    /// Teacher-configurable grading weights. One default per teacher, and optionally one per class (grade + section).
    public sealed class GradingScheme
    {
        public int Id { get; set; }
        public string GradeLevel { get; set; } = "";
        public string Section { get; set; } = "";
        public bool Transmute { get; set; }          // convert to the DepEd 60-100 scale
        public double PassingMark { get; set; } = 75;
        public List<SchemeComponent> Components { get; set; } = new();

        /// "class" = set for this class, "default" = the teacher's default, "built-in" = nothing saved yet.
        public string Origin { get; set; } = "built-in";

        public double TotalWeight => Components.Sum(c => c.Weight);

        public static GradingScheme BuiltIn() => new()
        {
            Components = new List<SchemeComponent>
            {
                new("Written Works / Quizzes", 30),
                new("Performance Tasks", 50),
                new("Term Exam", 20)
            }
        };
    }

    /// A grade the teacher recorded for one student on one assessment (score in points).
    public sealed record RecordedScore(int StudentId, int ExamId, string ExamTitle, string Component, int Total, double Score);
}
