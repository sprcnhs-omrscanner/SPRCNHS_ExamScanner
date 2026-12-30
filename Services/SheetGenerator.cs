using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace OMR_Form.Services
{
    /// <summary>
    /// Generates the printable A4 bubble sheet (our Form1_1.cs, moved out of the form).
    /// NEW: 4 solid black corner anchors (2 in the header, 2 in the footer). OmrScanner finds these
    /// to straighten the scan. Do NOT remove them or move them without updating OmrScanner's constants.
    /// </summary>
    public static class SheetGenerator
    {
        public const int MaxQuestions = 60;
        public const string TemplateId = "OMR-A4-4C-v2";

        // ---- layout of the answer grid ----
        // The answers are split into evenly filled columns (1 to 4, at most 15 rows each) and centred on the page.
        // The number of columns is the one that lets everything be drawn LARGEST: 20 items -> 2 columns of 10,
        // 12 items -> 2 x 6, 30 items -> 3 x 10, 60 items -> 4 x 15.
        // The FEWER the rows, the BIGGER everything is drawn (bubbles, numbers, spacing) so a short exam fills the
        // page instead of huddling at the top. "Scale" 1.0 = the compact 60-item sheet, 1.5 = the roomy sheet.
        // OmrScanner measures the bubble size itself, so it reads every scale.
        public const int MaxColumns = 4;
        public const int MaxRowsPerColumn = 15;
        private const float PageContentWidth = 595.28f - 72f;   // A4 width minus the two 36 pt margins
        private const float UsableWidth = PageContentWidth - 2f;  // 2 pt safety margin: exact-fit rows can throw on rounding
        private const float GridAreaHeight = 585f;               // vertical room for column header + rows (pt)
        private const float MaxRowPitch = 50f;                   // never space rows further apart than this
        private const float MinScale = 1.0f;
        private const float MaxScale = 1.5f;
        private const float MinColumnGap = 30f;
        private const float MaxColumnGap = 120f;
        private const int GroupSize = 5;                          // extra space after every 5th row,
        private const int MinLastGroup = 3;                       // ...but never leave fewer than 3 rows after a gap
        private const float GroupGapBase = 8f;                    // so students don't lose their place
        private const float HeaderHeightBase = 18.4f;             // "No. A B C D" line + padding, at scale 1

        public const float AnchorSize = 20f;          // pt. OmrScanner assumes this.
        private const float NumberColBase = 32f;
        private const float BubbleBase = 10f;

        /// Everything about the grid that depends on the scale, computed once per sheet.
        private readonly record struct GridMetrics(
            float Scale, float RowPitch, float Bubble, float BubblePitch,
            float NumberWidth, float BlockWidth, float FontSize, float GroupGap, float Stroke)
        {
            public static GridMetrics ForScale(float scale, float rowPitch)
            {
                float bubble = BubbleBase * scale;
                float bubblePitch = bubble * (1.7f + 0.42f * (scale - 1f));   // 17 pt at scale 1, ~28.7 pt at 1.5
                float number = NumberColBase * scale;
                return new GridMetrics(scale, rowPitch, bubble, bubblePitch, number,
                                       number + 4 * bubblePitch, 11f * scale, GroupGapBase * scale, 1f * scale);
            }
        }

        private static GridMetrics ComputeMetrics(int[] rowsPerColumn)
        {
            int rows = rowsPerColumn.Max();
            int columns = rowsPerColumn.Length;
            int groups = GapsIn(rows);

            // Few rows -> large scale. Solve "column header + rows + group gaps fit in the grid area" for the
            // row pitch, then derive the scale from the pitch (a few passes converge).
            float scale = MaxScale;
            float pitch = MaxRowPitch;
            for (int i = 0; i < 5; i++)
            {
                pitch = Math.Min(MaxRowPitch, (GridAreaHeight - HeaderHeightBase * scale - GroupGapBase * scale * groups) / rows);
                scale = Math.Clamp(pitch / 33f, MinScale, MaxScale);
            }

            // keep all the columns inside the page width
            while (scale > MinScale &&
                   columns * GridMetrics.ForScale(scale, pitch).BlockWidth + (columns - 1) * MinColumnGap > UsableWidth)
                scale = Math.Max(MinScale, scale - 0.05f);

            return GridMetrics.ForScale(scale, pitch);
        }

        public static void Generate(string savePath, int totalQuestions, string examTitle)
        {
            if (totalQuestions < 1 || totalQuestions > MaxQuestions)
                throw new ArgumentOutOfRangeException(nameof(totalQuestions), $"Use 1 to {MaxQuestions} questions.");

            QuestPDF.Settings.License = LicenseType.Community;
            string[] choices = { "A", "B", "C", "D" };

            Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(36);
                    page.DefaultTextStyle(x => x.FontSize(11).FontColor(Colors.Black));

                    // ---------- HEADER (top two anchors + student details) ----------
                    page.Header().PaddingBottom(15).Column(header =>
                    {
                        header.Item().Row(row =>
                        {
                            row.ConstantItem(AnchorSize).Height(AnchorSize).Background(Colors.Black);
                            row.RelativeItem().AlignCenter().AlignMiddle()
                                .Text(examTitle).SemiBold().FontSize(20);
                            row.ConstantItem(AnchorSize).Height(AnchorSize).Background(Colors.Black);
                        });

                        header.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Medium);

                        header.Item().PaddingTop(8).Row(row =>
                        {
                            row.RelativeItem(1).Text("Name: _______________________________________");
                            row.RelativeItem(1).Text("Date: ________________         Score: _________________");
                        });

                        header.Item().PaddingTop(6).Row(row =>
                        {
                            row.RelativeItem(1).Text("Grade & Section: _____________________________");
                            row.RelativeItem(1).Text("Gender: _____   LRN: ______________________________");
                        });

                        header.Item().PaddingTop(10).LineHorizontal(1).LineColor(Colors.Grey.Medium);
                    });

                    // ---------- ANSWER GRID: balanced columns, centred, scaled to fill the page ----------
                    int[] rowsPerColumn = RowsPerColumn(totalQuestions);
                    GridMetrics m = ComputeMetrics(rowsPerColumn);

                    page.Content().AlignCenter().PaddingTop(36).Row(grid =>
                    {
                        int columns = rowsPerColumn.Length;
                        float gap = columns == 1
                            ? 0f
                            : Math.Min(MaxColumnGap, (UsableWidth - columns * m.BlockWidth) / (columns - 1));

                        int next = 1;
                        for (int c = 0; c < columns; c++)
                        {
                            if (c > 0) grid.ConstantItem(gap);

                            int first = next;
                            int count = rowsPerColumn[c];
                            next += count;

                            grid.ConstantItem(m.BlockWidth).Column(col =>
                            {
                                col.Item().Element(x => BuildColumnHeader(x, choices, m));
                                for (int i = 0; i < count; i++)
                                {
                                    int n = first + i;
                                    col.Item().Element(x => BuildQuestionRow(x, n, choices.Length, m));
                                    if ((i + 1) % GroupSize == 0 && count - (i + 1) >= MinLastGroup)
                                        col.Item().Height(m.GroupGap);
                                }
                            });
                        }
                    });

                    // ---------- FOOTER (bottom two anchors + template identifier) ----------
                    page.Footer().PaddingTop(5).Row(row =>
                    {
                        row.ConstantItem(AnchorSize).Height(AnchorSize).Background(Colors.Black);
                        row.RelativeItem().AlignCenter().AlignMiddle()
                            .Text($"{TemplateId}  |  {totalQuestions} items  |  Shade the circle completely with a dark pencil or pen.")
                            .FontSize(8).FontColor(Colors.Grey.Darken1);
                        row.ConstantItem(AnchorSize).Height(AnchorSize).Background(Colors.Black);
                    });
                });
            })
            .GeneratePdf(savePath);
        }

        /// How many questions go in each column. Tries 1 to 4 columns and keeps the one that allows the largest
        /// drawing; a layout with more columns must be clearly larger (by 0.05 scale) to win, so short lists
        /// stay in a single column.
        public static int[] RowsPerColumn(int total)
        {
            int[]? best = null;
            float bestScale = 0f;
            for (int columns = 1; columns <= MaxColumns && columns <= total; columns++)
            {
                if ((int)Math.Ceiling(total / (double)columns) > MaxRowsPerColumn) continue;

                int[] candidate = SplitEvenly(total, columns);
                float scale = ComputeMetrics(candidate).Scale;
                if (best == null || scale > bestScale + 0.05f)
                {
                    best = candidate;
                    bestScale = scale;
                }
            }
            return best ?? SplitEvenly(total, MaxColumns);
        }

        /// Number of group gaps in a column of this many rows (a gap after every 5th row, unless fewer than 3 rows follow).
        private static int GapsIn(int rows)
        {
            int gaps = 0;
            for (int i = GroupSize; rows - i >= MinLastGroup; i += GroupSize) gaps++;
            return gaps;
        }

        /// 40 items in 3 columns -> 14, 13, 13 (earlier columns get the extra one).
        private static int[] SplitEvenly(int total, int columns)
        {
            int baseRows = total / columns;
            int extra = total % columns;
            var rows = new int[columns];
            for (int i = 0; i < columns; i++) rows[i] = baseRows + (i < extra ? 1 : 0);
            return rows;
        }

        private static void BuildColumnHeader(IContainer container, string[] choices, GridMetrics m)
        {
            container.PaddingBottom(6 * m.Scale).Row(row =>
            {
                row.ConstantItem(m.NumberWidth).AlignMiddle().AlignRight().PaddingRight(8 * m.Scale)
                    .Text("No.").FontSize(m.FontSize);

                foreach (string choice in choices)
                {
                    row.ConstantItem(m.BubblePitch).AlignMiddle().AlignCenter()
                        .Text(choice).FontSize(m.FontSize);
                }
            });
        }

        private static void BuildQuestionRow(IContainer container, int questionNumber, int choiceCount, GridMetrics m)
        {
            container.Height(m.RowPitch).Row(row =>
            {
                row.ConstantItem(m.NumberWidth).AlignMiddle().AlignRight().PaddingRight(8 * m.Scale)
                    .Text($"{questionNumber}.").FontSize(m.FontSize);

                for (int i = 0; i < choiceCount; i++)
                {
                    row.ConstantItem(m.BubblePitch).AlignMiddle().AlignCenter().Element(bubble =>
                    {
                        bubble.Width(m.Bubble).Height(m.Bubble)
                              .Border(m.Stroke).BorderColor(Colors.Black)
                              .CornerRadius(m.Bubble / 2f);
                    });
                }
            });
        }
    }
}
