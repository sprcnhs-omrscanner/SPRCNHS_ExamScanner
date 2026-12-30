namespace OMR_Form
{
    /// <summary>
    /// Loads images from the "Assets" folder that sits next to the .exe (copied there by the csproj).
    /// Returns null if the file is missing, so the app still runs without the artwork.
    /// </summary>
    internal static class AssetLoader
    {
        private static Icon? appIcon;

        /// The window / taskbar icon (Assets\favicon.ico). One shared instance for every form - never Dispose it.
        public static Icon? AppIcon => appIcon ??= LoadIcon();

        private static Icon? LoadIcon()
        {
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", "favicon.ico");
                if (File.Exists(path)) return new Icon(path);
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);   // fallback: the .exe's own icon
            }
            catch
            {
                return null;
            }
        }

        public static Image? Load(string fileName, Size? size = null)
        {
            try
            {
                string path = Path.Combine(AppContext.BaseDirectory, "Assets", fileName);
                if (!File.Exists(path)) return null;

                // read into memory first so the file is not locked
                using var ms = new MemoryStream(File.ReadAllBytes(path));
                using var img = Image.FromStream(ms);
                return size.HasValue ? new Bitmap(img, size.Value) : new Bitmap(img);
            }
            catch
            {
                return null;
            }
        }
    }
}
