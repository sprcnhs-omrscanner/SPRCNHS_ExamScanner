using System;
using System.Collections.Generic;
using System.Linq;

namespace OMR_Form
{
    public sealed record TermInfo(int Id, string Name, string SchoolYear, bool IsActive, int SortOrder)
    {
        public override string ToString() =>
            string.IsNullOrWhiteSpace(SchoolYear) ? Name : $"{Name} ({SchoolYear})";
    }
}
