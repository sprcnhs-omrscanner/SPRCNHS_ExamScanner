namespace OMR_Form.Services
{
    /// Settings a developer may want to change. Nothing here is saved by the app at run time.
    public static class AppConfig
    {
        public const string AppName = "School OMR";

        /// The tutorial video shown on the welcome screen (first sign-in of a new email) and under
        /// "Watch Tutorial" in the sidebar. Paste your YouTube link here: any of these forms works:
        ///   https://www.youtube.com/watch?v=XXXXXXXXXXX     https://youtu.be/XXXXXXXXXXX
        ///   https://www.youtube.com/embed/XXXXXXXXXXX       https://www.youtube.com/shorts/XXXXXXXXXXX
        /// While it is not a real link, the welcome screen says the video is not available yet and lets the user continue.
        public const string TutorialVideoUrl = "https://www.youtube.com/watch?v=REPLACE_WITH_YOUR_VIDEO_ID";

        /// Pulls the 11-character video id out of a YouTube link. False if the link is not recognised.
        public static bool TryGetYouTubeId(string url, out string videoId)
        {
            var m = System.Text.RegularExpressions.Regex.Match(url ?? "",
                @"(?:youtu\.be/|[?&]v=|/embed/|/shorts/|/live/)([A-Za-z0-9_-]{11})(?![A-Za-z0-9_-])");
            videoId = m.Success ? m.Groups[1].Value : "";
            return m.Success;
        }
    }
}
