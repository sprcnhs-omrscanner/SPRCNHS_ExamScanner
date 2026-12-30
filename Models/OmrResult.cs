using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Rect = OpenCvSharp.Rect;
using Size = OpenCvSharp.Size;

namespace OMR_Form.Services
{
    public class OmrResult
    {
        public bool Ok { get; set; }
        public string Error { get; set; } = "";
        public int Total { get; set; }
        public int Correct { get; set; }
        public List<QuestionResult> Questions { get; } = new();
        public int Flagged => Questions.Count(q => q.Flagged);
        public int Blank => Questions.Count(q => q.Status == "Blank");
        public byte[]? GradedPng { get; set; }        // warped sheet with green/red rings drawn on it
    }
}
