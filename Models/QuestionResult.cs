using OpenCvSharp;
using Point = OpenCvSharp.Point;
using Rect = OpenCvSharp.Rect;
using Size = OpenCvSharp.Size;

namespace OMR_Form.Services
{
    public class QuestionResult
    {
        public int Number { get; set; }
        public string Detected { get; set; } = "";   // "A".."D"; "" = blank; "*" = multiple
        public string Status { get; set; } = "OK";   // OK | Blank | Multiple | Faint
        public bool? Correct { get; set; }           // null when nothing gradable
        public bool Flagged => Status == "Multiple" || Status == "Faint";
    }
}
