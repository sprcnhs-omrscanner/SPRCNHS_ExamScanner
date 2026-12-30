using Windows.Data.Pdf;
using Windows.Storage.Streams;
using Windows.Storage;

namespace OMR_Form.Services
{
    /// <summary>
    /// Turns every page of a PDF into PNG bytes so OmrScanner can read it.
    /// Uses the PDF renderer that is built into Windows 10/11 (no extra NuGet package).
    /// Needs the "net10.0-windows10.0.19041.0" target framework in the csproj.
    /// </summary>
    public static class PdfRasterizer
    {
        /// Render resolution. 200 dpi is plenty: the scanner shrinks the sheet to ~1000 px wide anyway.
        public const double Dpi = 200;

        public static async Task<List<byte[]>> RenderPagesAsync(string pdfPath)
        {
            var pages = new List<byte[]>();

            StorageFile file = await StorageFile.GetFileFromPathAsync(Path.GetFullPath(pdfPath));
            PdfDocument doc = await PdfDocument.LoadFromFileAsync(file);   // throws if password-protected / corrupt

            for (uint i = 0; i < doc.PageCount; i++)
            {
                using PdfPage page = doc.GetPage(i);

                var options = new PdfPageRenderOptions
                {
                    // page.Size is in points (1/72 inch)
                    DestinationWidth = (uint)Math.Round(page.Size.Width * Dpi / 72.0),
                    DestinationHeight = (uint)Math.Round(page.Size.Height * Dpi / 72.0),
                    BackgroundColor = new Windows.UI.Color { A = 255, R = 255, G = 255, B = 255 }   // white; otherwise transparent areas can turn black
                };

                using var stream = new InMemoryRandomAccessStream();
                await page.RenderToStreamAsync(stream, options);

                var bytes = new byte[stream.Size];
                using var reader = new DataReader(stream.GetInputStreamAt(0));
                await reader.LoadAsync((uint)stream.Size);
                reader.ReadBytes(bytes);

                pages.Add(bytes);
            }

            return pages;
        }
    }
}
