namespace OMR_Form.Services
{

    /// Turns the grades the teacher recorded into one weighted grade per student.
    ///
    /// For each component (e.g. Performance Tasks 50%):  percent = total score / total points of its assessments.
    /// Initial grade = sum(weight x percent) / sum(weights of components that have at least one grade).
    /// So a grade can be shown early in the term; the "missing as zero" figure shows the worst case.
    public static class GradeCalculator
    {
        public static GradeSummary Compute(Student student, GradingScheme scheme, IEnumerable<RecordedScore> allScores)
        {
            var mine = allScores.Where(s => s.StudentId == student.Id).ToList();

            var components = new List<ComponentResult>();
            double weightWithData = 0, weightAll = 0, weighted = 0;

            foreach (var c in scheme.Components)
            {
                var inComponent = mine.Where(s => string.Equals(s.Component, c.Name, StringComparison.OrdinalIgnoreCase)).ToList();
                double scoreSum = inComponent.Sum(s => s.Score);
                double totalSum = inComponent.Sum(s => (double)s.Total);

                double? percent = null;
                if (inComponent.Count > 0 && totalSum > 0)
                    percent = 100.0 * scoreSum / totalSum;

                components.Add(new ComponentResult(c.Name, c.Weight, percent, inComponent.Count, scoreSum, totalSum));
                weightAll += c.Weight;
                if (percent.HasValue)
                {
                    weightWithData += c.Weight;
                    weighted += c.Weight * percent.Value;
                }
            }

            double? initial = weightWithData > 0 ? weighted / weightWithData : (double?)null;
            double? ifMissingZero = (weightWithData > 0 && weightAll > 0) ? weighted / weightAll : (double?)null;
            int? transmuted = initial.HasValue ? GradeMath.Transmute(initial.Value) : (int?)null;
            bool complete = components.Count > 0 && components.All(c => c.Percent.HasValue);
            int uncounted = mine.Count(s => !scheme.Components.Any(c =>
                string.Equals(c.Name, s.Component, StringComparison.OrdinalIgnoreCase)));

            return new GradeSummary(student, scheme, components, initial, ifMissingZero, transmuted, complete, uncounted);
        }

        /// Grades for many students. Each student is graded with the weights of THEIR class.
        public static List<GradeSummary> ComputeAll(IEnumerable<Student> students, string teacherEmail,
                                                    IReadOnlyList<RecordedScore> scores)
        {
            var schemes = new Dictionary<string, GradingScheme>(StringComparer.OrdinalIgnoreCase);
            var result = new List<GradeSummary>();
            foreach (var s in students)
            {
                string key = s.GradeLevel + "|" + s.Section;
                if (!schemes.TryGetValue(key, out var scheme))
                {
                    scheme = DatabaseHelper.GetScheme(teacherEmail, s.GradeLevel, s.Section);
                    schemes[key] = scheme;
                }
                result.Add(Compute(s, scheme, scores));
            }
            return result;
        }
    }
}
