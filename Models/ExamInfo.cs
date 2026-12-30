using System;
using System.Collections.Generic;
using System.Linq;

namespace OMR_Form
{
    /// An assessment. Scanned exams have an answer key; manual ones (IsManual) are just a title + total points.
    public record ExamInfo(int Id, string Title, int ItemCount, string Component = "", bool IsManual = false, int TermId = 1)
    {
        public override string ToString() => IsManual ? $"{Title} ({ItemCount} pts, manual)" : $"{Title} ({ItemCount} items)";
    }

    /// How one item of a scanned exam performed across the class.
    public sealed record ItemStat(int ItemNo, int Total, int Correct, string MostChosenWrong, int MostChosenWrongCount);
}
