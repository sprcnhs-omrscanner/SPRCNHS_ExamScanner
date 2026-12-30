using System.Text;

namespace OMR_Form.Services
{
    /// Plain-language notes for a scan (used by Scan & Check and by the student view).
    public static class ScanReport
    {
        public static string Describe(string label, OmrResult? r, string? error)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Sheet: {label}");

            if (r == null)
            {
                sb.AppendLine("Status: FAILED (not saved)");
                sb.AppendLine();
                sb.AppendLine("Why: " + error);
                sb.AppendLine();
                if (error != null && error.Contains("corner markers", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine("What to do: rescan so all 4 black corner squares are visible and the page is flat. " +
                                  "Sheets printed before the corner squares were added cannot be read - reprint from Answer Key & Sheet Generator.");
                else if (error != null && error.Contains("rows of 4", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine("What to do: check the exam's item count matches the printed sheet, then rescan " +
                                  "(flat, well lit, no shadows or folds).");
                else if (error != null && !error.StartsWith("Could not open", StringComparison.OrdinalIgnoreCase))
                    sb.AppendLine("What to do: try rescanning at 200-300 dpi.");
                return sb.ToString().TrimEnd();
            }

            double pct = r.Total > 0 ? 100.0 * r.Correct / r.Total : 0;
            sb.AppendLine($"Score: {r.Correct} / {r.Total}  ({pct:0.#}%)");
            sb.AppendLine(r.Flagged > 0
                ? $"Status: NEEDS REVIEW - {r.Flagged} item(s) flagged"
                : "Status: OK - no items flagged");

            var blanks = r.Questions.Where(q => q.Status == "Blank").Select(q => "#" + q.Number).ToList();
            sb.AppendLine();
            sb.AppendLine(blanks.Count > 0
                ? $"Unanswered (0 points): {string.Join(", ", blanks)}"
                : "Unanswered: none");

            var flagged = r.Questions.Where(q => q.Flagged).ToList();
            if (flagged.Count > 0)
            {
                sb.AppendLine();
                sb.AppendLine("Please check these on the paper:");
                foreach (var q in flagged)
                {
                    if (q.Status == "Multiple")
                        sb.AppendLine($"  #{q.Number}: more than one bubble shaded - not graded, no points");
                    else
                        sb.AppendLine($"  #{q.Number}: faint mark, read as {q.Detected} - " +
                                      (q.Correct == true ? "counted correct" : "counted wrong") + " (unsure)");
                }
            }

            sb.AppendLine();
            sb.AppendLine("Graded image: green ring = correct answer, red = wrong answer, orange = needs review.");
            return sb.ToString().TrimEnd();
        }
    }

}
