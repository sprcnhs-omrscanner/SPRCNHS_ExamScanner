using OpenCvSharp;
// WinForms projects import System.Drawing globally, so say which Point/Size/Rect we mean:
using Point = OpenCvSharp.Point;
using Size = OpenCvSharp.Size;
using Rect = OpenCvSharp.Rect;

namespace OMR_Form.Services
{

    /// <summary>
    /// Pipeline (matches FLOWCHART.pdf):
    ///  1. load image
    ///  2. find the 4 corner anchors (solid black squares)  -> else "rescan" error
    ///  3. perspective-warp to a flat, fixed-size sheet
    ///  4. find bubbles (circles) and group them into rows of 4 (A-D), left column then right column
    ///  5. measure darkness of each bubble -> blank / faint / marked / multiple
    ///  6. compare with the answer key, count score, draw the graded image
    /// Layout constants below must match SheetGenerator.
    /// </summary>
    public class OmrScanner
    {
        // ---- Sheet geometry (points, from SheetGenerator: A4, 36pt margins, 20pt anchors) ----
        private const double AnchorSpanXpt = 503.28;   // distance between left/right anchor centers
        private const double AnchorSpanYpt = 750.0;    // distance between top/bottom anchor centers
        private const double PxPerPt = 2.0;            // warped resolution
        private const int WarpMargin = 50;
        private const double BubblePx = 10 * PxPerPt;  // bubble diameter in warped pixels

        // ---- Tunables (adjust after testing on real scans) ----
        public double MarkedThreshold { get; set; } = 0.30;  // darkness >= this = shaded
        public double FaintThreshold { get; set; } = 0.10;   // between faint and marked = "faint" warning
        private const double InnerRadiusFactor = 0.65;       // measure inside the circle, skip the printed outline
        private const double RowTolerancePx = 14;             // absorbs minor warp/DPI jitter
        // The sheet is printed at a "scale" that depends on the number of items (1.0 = compact 60-item sheet,
        // up to 1.5 = roomy short sheet). Bubbles, spacing and numbers all grow together, so the scanner tries each
        // scale in turn and keeps the one that reads exactly the expected number of rows.
        private const double MinSheetScale = 0.95;
        private const double MaxSheetScale = 1.65;
        private const double SheetScaleStep = 0.05;
        private const double BubbleOutlinePx = 2;                  // the printed outline adds ~1 px each side
        private const double BlockTolerancePx = 18;                // rows of the same column start at (almost) the same x
        private const double SizeToleranceRatio = 0.30;            // tolerates anti-aliased/closed rings

        private sealed record Bubble(float Cx, float Cy, float R);

        /// Scan an image file (jpg/png/tif/bmp).
        public OmrResult Process(string imagePath, string[] answerKey)
        {
            try
            {
                // Read the bytes ourselves: OpenCV's ImRead can fail on paths with non-English characters.
                return ProcessBytes(File.ReadAllBytes(imagePath), answerKey);
            }
            catch (Exception ex)
            {
                return new OmrResult { Total = answerKey.Length, Error = "Could not read the file: " + ex.Message };
            }
        }

        /// Scan an encoded image (PNG/JPG bytes). PDF pages are rendered to PNG bytes by PdfRasterizer and come here.
        public OmrResult ProcessBytes(byte[] imageBytes, string[] answerKey)
        {
            var result = new OmrResult { Total = answerKey.Length };
            try
            {
                using var src = Cv2.ImDecode(imageBytes, ImreadModes.Color);
                if (src.Empty())
                {
                    result.Error = "Could not read the image data.";
                    return result;
                }
                return ProcessInternal(src, answerKey, result);
            }
            catch (Exception ex)
            {
                result.Ok = false;
                result.Error = "Processing error: " + ex.Message;
                return result;
            }
        }

        private OmrResult ProcessInternal(Mat src, string[] key, OmrResult result)
        {
            int total = key.Length;
            if (total < 1 || total > SheetGenerator.MaxQuestions)
            {
                result.Error = $"Answer key must have 1 to {SheetGenerator.MaxQuestions} items.";
                return result;
            }

            // 2. Corner anchors
            Point2f[]? anchors = FindAnchors(src);
            if (anchors == null)
            {
                result.Error = "Could not find the 4 corner markers. Poor alignment or image quality - please rescan.";
                return result;
            }

            // 3. Perspective transform
            int outW = (int)(AnchorSpanXpt * PxPerPt) + 2 * WarpMargin;
            int outH = (int)(AnchorSpanYpt * PxPerPt) + 2 * WarpMargin;
            var dst = new[]
            {
                new Point2f(WarpMargin, WarpMargin),
                new Point2f(outW - WarpMargin, WarpMargin),
                new Point2f(outW - WarpMargin, outH - WarpMargin),
                new Point2f(WarpMargin, outH - WarpMargin)
            };
            using var M = Cv2.GetPerspectiveTransform(anchors, dst);
            using var warped = new Mat();
            Cv2.WarpPerspective(src, warped, M, new Size(outW, outH));

            using var gray = new Mat();
            Cv2.CvtColor(warped, gray, ColorConversionCodes.BGR2GRAY);
            using var blur = new Mat();
            Cv2.GaussianBlur(gray, blur, new Size(3, 3), 0);
            using var bin = new Mat();
            Cv2.Threshold(blur, bin, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
            using (var kernel = Cv2.GetStructuringElement(MorphShapes.Ellipse, new Size(3, 3)))
                Cv2.MorphologyEx(bin, bin, MorphTypes.Close, kernel);

            // paper brightness = average gray of everything that is NOT ink
            using var paperMask = new Mat();
            Cv2.BitwiseNot(bin, paperMask);
            double paper = Math.Max(1, Cv2.Mean(gray, paperMask).Val0);

            // 4. Find every circle-like shape once, then look for a sheet scale at which they form exactly
            //    `total` A-B-C-D rows (4 evenly spaced bubbles in a line). Rows are numbered column by column,
            //    top to bottom, which is how the sheet is printed. Round letters in the title never form a run of
            //    four evenly spaced circles of the right size, so they are ignored.
            var candidates = FindCircleCandidates(bin);
            int[] expectedCols = SheetGenerator.RowsPerColumn(total);

            List<List<Bubble>>? rows = null;
            List<List<Bubble>>? bestRows = null;      // the most complete set of cleanly read rows (for the fallback)
            int bestScore = int.MaxValue;
            int bestCount = 0;

            for (double scale = MinSheetScale; scale <= MaxSheetScale + 1e-6; scale += SheetScaleStep)
            {
                double d = BubblePx * scale + BubbleOutlinePx;            // expected bubble diameter in pixels
                var sameSize = candidates.Where(c => Math.Abs(c.R * 2 - d) <= d * SizeToleranceRatio).ToList();
                var found = FindQuestionRows(sameSize, total, d * 1.35, d * 2.5);

                if (found.Count == total)
                {
                    rows = found;
                    break;
                }

                if (found.Count <= total && found.Count > (bestRows?.Count ?? 0))
                    bestRows = found;

                int diff = Math.Abs(found.Count - total);
                if (diff < bestScore || (diff == bestScore && found.Count > bestCount))
                {
                    bestScore = diff;
                    bestCount = found.Count;
                }
            }

            // Fallback for messy shading: a bubble that is shaded far outside its circle, or two neighbouring marks that
            // melted into one blob, no longer looks like a clean circle, so its row was not found above. The sheet
            // is a regular grid though, so rebuild the grid from the rows that WERE read cleanly and pick up the rest.
            if (rows == null && bestRows != null && bestRows.Count > 0)
                rows = RebuildRowsFromGrid(bin, bestRows, total);

            if (rows == null)
            {
                string layoutHint = string.Join("+", expectedCols);
                result.Error = $"Expected {total} rows of 4 bubbles ({layoutHint}) but could only read {bestCount} " +
                               $"({candidates.Count} round shapes found). Check that the exam's item count matches the sheet, " +
                               "or rescan (flat, well lit, all 4 corner squares visible).";
                return result;
            }
            string[] choices = { "A", "B", "C", "D" };

            // 5 + 6. Read each row, grade it
            using var graded = warped.Clone();
            var green = new Scalar(0, 180, 0);
            var red = new Scalar(0, 0, 220);
            var orange = new Scalar(0, 140, 255);

            for (int i = 0; i < total; i++)
            {
                var row = rows[i];
                double[] dark = row.Select(b => Darkness(gray, b, paper)).ToArray();

                var q = new QuestionResult { Number = i + 1 };
                var marked = Enumerable.Range(0, 4).Where(k => dark[k] >= MarkedThreshold).ToList();
                int detectedIdx = -1;

                if (marked.Count == 1)
                {
                    detectedIdx = marked[0];
                    q.Detected = choices[detectedIdx];
                    q.Status = "OK";
                }
                else if (marked.Count > 1)
                {
                    q.Detected = "*";
                    q.Status = "Multiple";       // flag for teacher; never guess
                }
                else
                {
                    int best = Array.IndexOf(dark, dark.Max());
                    if (dark[best] >= FaintThreshold)
                    {
                        detectedIdx = best;
                        q.Detected = choices[best];
                        q.Status = "Faint";      // uncertain: graded tentatively but flagged
                    }
                    else
                    {
                        q.Status = "Blank";      // unanswered: zero points
                    }
                }

                string k2 = (key[i] ?? "").Trim().ToUpperInvariant();
                int keyIdx = Array.IndexOf(choices, k2);

                if (detectedIdx >= 0)
                    q.Correct = (choices[detectedIdx] == k2);
                else
                    q.Correct = q.Status == "Blank" ? false : (bool?)null;
                if (q.Correct == true) result.Correct++;
                result.Questions.Add(q);

                // draw feedback
                if (keyIdx >= 0)
                    DrawRing(graded, row[keyIdx], green, 3);
                if (q.Status == "Multiple")
                    foreach (int m in marked) DrawRing(graded, row[m], orange, 3);
                else if (detectedIdx >= 0 && detectedIdx != keyIdx)
                    DrawRing(graded, row[detectedIdx], q.Status == "Faint" ? orange : red, 3);
            }

            Cv2.PutText(graded, $"Score: {result.Correct}/{total}", new Point(WarpMargin, 30),
                HersheyFonts.HersheySimplex, 0.9, new Scalar(0, 0, 0), 2);

            Cv2.ImEncode(".png", graded, out byte[] png);
            result.GradedPng = png;
            result.Ok = true;
            return result;
        }

        // ---------- helpers ----------

        /// Finds the 4 solid black squares nearest to the 4 image corners. Returns TL, TR, BR, BL centers.
        private static Point2f[]? FindAnchors(Mat src)
        {
            using var gray = new Mat();
            Cv2.CvtColor(src, gray, ColorConversionCodes.BGR2GRAY);
            using var blur = new Mat();
            Cv2.GaussianBlur(gray, blur, new Size(5, 5), 0);
            using var bin = new Mat();
            // Otsu, but never above 110: on a gray scanner bed or a table the Otsu level can climb past the
            // paper and swallow the whole page. The corner squares are solid black, so 110 is safe.
            double level = Cv2.Threshold(blur, bin, 0, 255, ThresholdTypes.BinaryInv | ThresholdTypes.Otsu);
            if (level > 110)
                Cv2.Threshold(blur, bin, 110, 255, ThresholdTypes.BinaryInv);

            Cv2.FindContours(bin, out Point[][] contours, out HierarchyIndex[] hier,
                RetrievalModes.External, ContourApproximationModes.ApproxSimple);

            double imgArea = (double)src.Width * src.Height;
            var cands = new List<Point2f>();

            foreach (var c in contours)
            {
                double area = Cv2.ContourArea(c);
                if (area < imgArea * 0.0003 || area > imgArea * 0.006) continue;

                RotatedRect rr = Cv2.MinAreaRect(c);
                double w = rr.Size.Width, h = rr.Size.Height;
                if (w < 1 || h < 1) continue;
                double aspect = w / h;
                double fill = area / (w * h);           // square ~1.0, circle ~0.78
                if (aspect < 0.8 || aspect > 1.25 || fill < 0.85) continue;

                cands.Add(rr.Center);
            }

            if (cands.Count < 4) return null;

            float W = src.Width, H = src.Height;
            var corners = new[] { new Point2f(0, 0), new Point2f(W, 0), new Point2f(W, H), new Point2f(0, H) };
            var chosen = new Point2f[4];
            for (int i = 0; i < 4; i++)
            {
                chosen[i] = cands.OrderBy(p => (p.X - corners[i].X) * (p.X - corners[i].X) +
                                               (p.Y - corners[i].Y) * (p.Y - corners[i].Y)).First();
            }
            return chosen.Distinct().Count() == 4 ? chosen : null;
        }

        /// Finds every circle-shaped outline, of any plausible size (sheets are printed at several scales).
        private static List<Bubble> FindCircleCandidates(Mat bin)
        {
            Cv2.FindContours(bin, out Point[][] contours, out HierarchyIndex[] hier,
                RetrievalModes.External, ContourApproximationModes.ApproxSimple);

            var list = new List<Bubble>();
            double min = BubblePx * MinSheetScale * 0.7, max = BubblePx * MaxSheetScale * 1.35;

            foreach (var c in contours)
            {
                Rect r = Cv2.BoundingRect(c);
                if (r.Width < min || r.Width > max || r.Height < min || r.Height > max) continue;

                double aspect = (double)r.Width / r.Height;
                if (aspect < 0.75 || aspect > 1.33) continue;

                double area = Cv2.ContourArea(c);
                double peri = Cv2.ArcLength(c, true);
                if (peri < 1) continue;
                double circularity = 4 * Math.PI * area / (peri * peri);
                if (circularity < 0.7) continue;

                list.Add(new Bubble(r.X + r.Width / 2f, r.Y + r.Height / 2f, (r.Width + r.Height) / 4f));
            }
            return list;
        }

        private readonly record struct LooseShape(double Cx, double Cy, double W, double H);

        private sealed class RebuiltRow
        {
            public int Block { get; init; }
            public double Y { get; init; }
            public double[] Xs { get; init; } = Array.Empty<double>();
            public int Support { get; init; }       // how many shapes were found on this row
            public bool Clean { get; init; }        // true if the row was also read cleanly in the first pass
        }

        private static double MedianOf(IEnumerable<double> values)
        {
            var sorted = values.OrderBy(v => v).ToList();
            return sorted.Count % 2 == 1
                ? sorted[sorted.Count / 2]
                : (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2.0;
        }

        /// Rebuilds the answer grid from the cleanly read rows and returns every row of it, including rows whose
        /// bubbles are smeared, overfilled or merged. Returns null if the result does not add up to `total` rows
        /// (the caller then reports a "please rescan" error, so a messy sheet is never graded from a wrong grid).
        private static List<List<Bubble>>? RebuildRowsFromGrid(Mat bin, List<List<Bubble>> clean, int total)
        {
            if (clean.Count == 0) return null;

            // 1. the printed columns ("blocks") and the exact x position of A, B, C, D in each
            var blocks = new List<List<List<Bubble>>>();
            foreach (var r in clean.OrderBy(r => r[0].Cx))
            {
                double rx = r.Average(b => (double)b.Cx);
                var block = blocks.FirstOrDefault(bl =>
                    Math.Abs(bl.Average(row => row.Average(b => (double)b.Cx)) - rx) <= BlockTolerancePx * 2.5);
                if (block != null) block.Add(r); else blocks.Add(new List<List<Bubble>> { r });
            }
            blocks = blocks.OrderBy(bl => bl.Average(row => row.Average(b => (double)b.Cx))).ToList();

            double radius = MedianOf(clean.SelectMany(r => r).Select(b => (double)b.R));
            double d = radius * 2;

            // 2. the normal distance between two rows, and the distances seen on this sheet
            var gaps = new List<double>();
            foreach (var bl in blocks)
            {
                var ys = bl.Select(r => r.Average(b => (double)b.Cy)).OrderBy(y => y).ToList();
                for (int i = 0; i + 1 < ys.Count; i++) gaps.Add(ys[i + 1] - ys[i]);
            }
            if (gaps.Count == 0) return null;
            var normalGaps = gaps.Where(g => g > d * 1.2).ToList();
            double pitch = normalGaps.Count > 0 ? normalGaps.Min() : MedianOf(gaps);
            var knownGaps = gaps.Select(g => Math.Round(g)).Distinct().ToList();

            // 3. every dark shape on the page, whatever its outline looks like
            Cv2.FindContours(bin, out Point[][] contours, out HierarchyIndex[] hier,
                RetrievalModes.External, ContourApproximationModes.ApproxSimple);
            var shapes = new List<LooseShape>();
            foreach (var c in contours)
            {
                Rect r = Cv2.BoundingRect(c);
                shapes.Add(new LooseShape(r.X + r.Width / 2.0, r.Y + r.Height / 2.0, r.Width, r.Height));
            }

            // 4. per column: group the shapes into rows, then follow the regular row spacing up and down
            //    from the cleanly read rows. Shapes smaller than a bubble (letters, digits) are ignored.
            var rebuilt = new List<RebuiltRow>();
            for (int bi = 0; bi < blocks.Count; bi++)
            {
                var bl = blocks[bi];
                double[] xs = Enumerable.Range(0, 4).Select(k => MedianOf(bl.Select(r => (double)r[k].Cx))).ToArray();
                var cleanYs = bl.Select(r => r.Average(b => (double)b.Cy)).ToList();
                double step = xs[1] - xs[0];
                double xLo = xs[0] - 0.6 * step, xHi = xs[3] + 0.6 * step;

                var inBlock = shapes
                    .Where(s => s.Cx >= xLo && s.Cx <= xHi &&
                                s.H >= 0.9 * d && s.H <= 2.2 * d && s.W >= 0.9 * d && s.W <= 3.2 * d)
                    .OrderBy(s => s.Cy).ToList();

                var clusters = new List<List<LooseShape>>();
                foreach (var s in inBlock)
                {
                    if (clusters.Count > 0 && Math.Abs(s.Cy - clusters[^1].Average(t => t.Cy)) <= 0.3 * pitch)
                        clusters[^1].Add(s);
                    else
                        clusters.Add(new List<LooseShape> { s });
                }
                var centers = clusters.Select(cl => MedianOf(cl.Select(t => t.Cy))).ToList();

                var chain = new HashSet<int>();
                for (int i = 0; i < centers.Count; i++)
                    if (cleanYs.Any(y => Math.Abs(centers[i] - y) <= 0.3 * pitch)) chain.Add(i);

                bool grew = true;
                while (grew)
                {
                    grew = false;
                    for (int i = 0; i < centers.Count; i++)
                    {
                        if (chain.Contains(i)) continue;
                        bool follows = (chain.Contains(i - 1) && Math.Abs(centers[i] - centers[i - 1]) <= 1.45 * pitch) ||
                                       (chain.Contains(i + 1) && Math.Abs(centers[i] - centers[i + 1]) <= 1.45 * pitch);
                        if (follows) { chain.Add(i); grew = true; }
                    }
                }

                foreach (int i in chain.OrderBy(i => i))
                    rebuilt.Add(new RebuiltRow
                    {
                        Block = bi,
                        Y = centers[i],
                        Xs = xs,
                        Support = clusters[i].Count,
                        Clean = cleanYs.Any(y => Math.Abs(centers[i] - y) <= 0.3 * pitch)
                    });
            }

            rebuilt = rebuilt.OrderBy(r => r.Block).ThenBy(r => r.Y).ToList();

            // 5. too many rows (e.g. text just below the last row): drop the end row that fits the spacing least
            double Misfit(RebuiltRow row, List<RebuiltRow> blk)
            {
                int i = blk.IndexOf(row);
                var neighbour = i == 0 ? blk[1] : blk[^2];
                double g = Math.Abs(row.Y - neighbour.Y);
                return knownGaps.Min(n => Math.Abs(g - n));
            }

            while (rebuilt.Count > total)
            {
                var ends = new List<(double Misfit, int Support, RebuiltRow Row)>();
                foreach (var grp in rebuilt.GroupBy(r => r.Block))
                {
                    var blk = grp.OrderBy(r => r.Y).ToList();
                    if (blk.Count < 2) continue;
                    foreach (var e in new[] { blk[0], blk[^1] })
                        if (!e.Clean) ends.Add((Misfit(e, blk), e.Support, e));
                }
                if (ends.Count == 0) return null;
                rebuilt.Remove(ends.OrderByDescending(t => t.Misfit).ThenBy(t => t.Support).First().Row);
            }

            if (rebuilt.Count != total) return null;

            return rebuilt
                .Select(r => r.Xs.Select(x => new Bubble((float)x, (float)r.Y, (float)radius)).ToList())
                .ToList();
        }

        private static List<List<Bubble>> FindQuestionRows(List<Bubble> bubbles, int expected, double pitchMin, double pitchMax)
        {
            // 1. bubbles that sit on the same horizontal line
            var lines = new List<List<Bubble>>();
            foreach (var b in bubbles.OrderBy(x => x.Cy))
            {
                if (lines.Count > 0 && Math.Abs(b.Cy - lines[^1].Average(x => x.Cy)) <= RowTolerancePx)
                    lines[^1].Add(b);
                else
                    lines.Add(new List<Bubble> { b });
            }

            // 2. on each line, take runs of 4 evenly spaced bubbles = one question (A, B, C, D)
            var found = new List<List<Bubble>>();
            foreach (var line in lines)
            {
                var sorted = line.OrderBy(x => x.Cx).ToList();
                int i = 0;
                while (i + 3 < sorted.Count)
                {
                    bool evenlySpaced = true;
                    for (int k = 0; k < 3; k++)
                    {
                        double gap = sorted[i + k + 1].Cx - sorted[i + k].Cx;
                        if (gap < pitchMin || gap > pitchMax) { evenlySpaced = false; break; }
                    }
                    if (evenlySpaced) { found.Add(sorted.GetRange(i, 4)); i += 4; }
                    else i++;
                }
            }

            // 3. group the rows into printed columns (their centers line up), leftmost column first
            var blocks = new List<List<List<Bubble>>>();
            foreach (var r in found.OrderBy(r => r[0].Cx))
            {
                double rX = r.Average(b => b.Cx);
                var block = blocks.FirstOrDefault(bl =>
                    Math.Abs(bl.Average(row => row.Average(b => b.Cx)) - rX) <= BlockTolerancePx * 2.5);
                if (block != null) block.Add(r); else blocks.Add(new List<List<Bubble>> { r });
            }

            // Guard 1: a "row" far above/below the rest of its column is not part of it
            // (e.g. four round letters in a silly title that happen to be evenly spaced).
            foreach (var bl in blocks)
            {
                bl.Sort((a, b) => a.Average(x => x.Cy).CompareTo(b.Average(x => x.Cy)));
                while (bl.Count >= 3)
                {
                    var gaps = new List<double>();
                    for (int i = 0; i + 1 < bl.Count; i++)
                        gaps.Add(bl[i + 1].Average(x => x.Cy) - bl[i].Average(x => x.Cy));
                    double median = gaps.OrderBy(g => g).ElementAt(gaps.Count / 2);
                    if (gaps[0] > 2.2 * median) bl.RemoveAt(0);
                    else if (gaps[gaps.Count - 1] > 2.2 * median) bl.RemoveAt(bl.Count - 1);
                    else break;
                }
            }

            // Guard 2: too many rows found -> drop the smallest column(s) if that leaves exactly the expected number.
            int RowCount() => blocks.Sum(b => b.Count);
            while (RowCount() > expected && blocks.Count > 1)
            {
                var smallest = blocks.OrderBy(b => b.Count).First();
                if (RowCount() - smallest.Count >= expected) blocks.Remove(smallest);
                else break;
            }

            var ordered = new List<List<Bubble>>();
            foreach (var block in blocks.OrderBy(bl => bl.Average(r => r[0].Cx)))
                ordered.AddRange(block.OrderBy(r => r.Average(x => x.Cy)));
            return ordered;
        }

        /// 0 = same brightness as paper, 1 = pure black. Measured inside the bubble only.
        private static double Darkness(Mat gray, Bubble b, double paper)
        {
            int r = (int)Math.Round(b.R);
            int x0 = Math.Max(0, (int)b.Cx - r), y0 = Math.Max(0, (int)b.Cy - r);
            int x1 = Math.Min(gray.Width, (int)b.Cx + r + 1), y1 = Math.Min(gray.Height, (int)b.Cy + r + 1);

            using var roi = new Mat(gray, new Rect(x0, y0, x1 - x0, y1 - y0));
            using var mask = new Mat(roi.Size(), MatType.CV_8UC1, Scalar.All(0));
            Cv2.Circle(mask, new Point((int)b.Cx - x0, (int)b.Cy - y0),
                Math.Max(2, (int)(b.R * InnerRadiusFactor)), Scalar.All(255), -1);

            double mean = Cv2.Mean(roi, mask).Val0;
            return Math.Max(0, 1 - mean / paper);
        }

        private static void DrawRing(Mat img, Bubble b, Scalar color, int thickness)
        {
            Cv2.Circle(img, new Point((int)b.Cx, (int)b.Cy), (int)(b.R + 4), color, thickness);
        }
    }
}