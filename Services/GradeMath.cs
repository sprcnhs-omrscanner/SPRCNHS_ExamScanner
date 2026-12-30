using System.Globalization;

namespace OMR_Form.Services
{

    /// Plain maths used by the analytics screens and calculators. No UI, no database.
    public static class GradeMath
    {
        /// Mean, median, mode(s), range and standard deviation. Null when there are no values.
        public static StatsSummary? Summarize(IEnumerable<double> values)
        {
            var v = values.OrderBy(x => x).ToList();
            if (v.Count == 0) return null;

            double sum = v.Sum();
            double mean = sum / v.Count;
            double median = v.Count % 2 == 1
                ? v[v.Count / 2]
                : (v[v.Count / 2 - 1] + v[v.Count / 2]) / 2.0;

            // Mode: the most frequent value(s). If every value appears once there is no mode.
            var groups = v.GroupBy(x => Math.Round(x, 4)).Select(g => (Value: g.Key, Count: g.Count())).ToList();
            int top = groups.Max(g => g.Count);
            var modes = top == 1
                ? new List<double>()
                : groups.Where(g => g.Count == top).Select(g => g.Value).OrderBy(x => x).ToList();

            double squares = v.Sum(x => (x - mean) * (x - mean));
            double sample = v.Count > 1 ? Math.Sqrt(squares / (v.Count - 1)) : 0;
            double population = Math.Sqrt(squares / v.Count);

            return new StatsSummary(v.Count, sum, mean, median, modes, top == 1 ? 0 : top,
                                    v[0], v[v.Count - 1], v[v.Count - 1] - v[0], sample, population);
        }

        /// DepEd K-12 transmutation: initial grade (0-100) -> transmuted grade (60-100).
        ///   100            -> 100
        ///   60 to 99.99    -> 75 + 1 point for every 1.6 above 60   (60 -> 75, 98.4 -> 99)
        ///   below 60       -> 60 + 1 point for every 4              (0 -> 60, 56 -> 74)
        /// Please check it against your school's current DepEd guidance before relying on it for report cards.
        public static int Transmute(double initialGrade)
        {
            double g = Math.Round(Math.Clamp(initialGrade, 0, 100), 2);
            if (g >= 100) return 100;
            if (g >= 60) return 75 + (int)Math.Floor((g - 60) / 1.6 + 1e-9);
            return 60 + (int)Math.Floor(g / 4 + 1e-9);
        }

        /// DepEd descriptor for a (transmuted) grade.
        public static string Descriptor(double grade) =>
            grade >= 90 ? "Outstanding" :
            grade >= 85 ? "Very Satisfactory" :
            grade >= 80 ? "Satisfactory" :
            grade >= 75 ? "Fairly Satisfactory" :
                          "Did Not Meet Expectations";

        /// Reads numbers separated by spaces, commas, semicolons or new lines. Decimals use a dot (85.5).
        public static bool TryParseNumbers(string text, out List<double> values, out List<string> invalid)
        {
            values = new List<double>();
            invalid = new List<string>();
            var separators = new[] { ' ', ',', ';', '\t', '\r', '\n' };
            foreach (string token in text.Split(separators, StringSplitOptions.RemoveEmptyEntries))
            {
                if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double v))
                    values.Add(v);
                else
                    invalid.Add(token);
            }
            return invalid.Count == 0 && values.Count > 0;
        }

        public static string Fmt(double v, int decimals = 2) =>
            v.ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
    }
}
