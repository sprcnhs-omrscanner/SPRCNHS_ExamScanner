using System.Text;

namespace OMR_Form.Services
{
    /// Scans ONE sheet for the student view: an image, or the first page of a PDF.
    public static class StudentScanService
    {
        public sealed record Outcome(OmrResult Result, int PageCount);

        public static async Task<Outcome> ScanFirstSheetAsync(string path, string[] answerKey)
        {
            var scanner = new OmrScanner();

            if (Path.GetExtension(path).Equals(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                List<byte[]> pages = await Task.Run(() => PdfRasterizer.RenderPagesAsync(path));
                if (pages.Count == 0)
                    return new Outcome(new OmrResult { Total = answerKey.Length, Error = "The PDF has no pages." }, 0);

                OmrResult fromPdf = await Task.Run(() => scanner.ProcessBytes(pages[0], answerKey));
                return new Outcome(fromPdf, pages.Count);
            }

            byte[] bytes = await Task.Run(() => File.ReadAllBytes(path));
            OmrResult fromImage = await Task.Run(() => scanner.ProcessBytes(bytes, answerKey));
            return new Outcome(fromImage, 1);
        }
    }
}
