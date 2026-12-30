namespace OMR_Form.Services
{
    public sealed record GradeSummary(
        Student Student, GradingScheme Scheme, IReadOnlyList<ComponentResult> Components,
        double? Initial, double? InitialIfMissingAsZero, int? Transmuted, bool Complete, int UncountedAssessments)
    {
        /// The grade used in reports and analytics: the transmuted grade if the scheme says so, otherwise the initial grade.
        public double? Final
        {
            get
            {
                if (Scheme.Transmute) return Transmuted.HasValue ? Transmuted.Value : (double?)null;
                return Initial.HasValue ? Math.Round(Initial.Value, 2) : (double?)null;
            }
        }

        public bool? Passed => Final.HasValue ? Final.Value >= Scheme.PassingMark : (bool?)null;
    }
}
