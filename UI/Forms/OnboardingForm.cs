using System.Diagnostics;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using OMR_Form.Services;

namespace OMR_Form
{
    /// <summary>
    /// The welcome screen. Shown once, right after a NEW email signs in for the first time, and again on demand from
    /// the sidebar ("Watch Tutorial", replay mode).
    ///
    /// The tutorial video plays inside the app (WebView2 + the YouTube player page in Assets\onboarding\player.html).
    ///
    ///   Close - closes the window. Nothing is remembered, so it appears again at the next sign-in.
    ///   Skip  - skips the tutorial. Remembered: it is not shown again.
    ///   Next  - continues to the app. Remembered. Disabled until the person has started the video.
    ///
    /// So that nobody gets stuck, Next also unlocks when the video cannot be loaded here (offline, no WebView2
    /// runtime, link not set) or after the person opened the video on YouTube instead.
    /// </summary>
    internal sealed class OnboardingForm : Form
    {
        private const string VirtualHost = "appassets.example";     // https://appassets.example/ is mapped to Assets\onboarding
        private const int LoadTimeoutMs = 20000;

        private readonly string email;
        private readonly bool replay;

        private readonly WebView2 webView = new() { DefaultBackgroundColor = Color.Black };
        private readonly Label lblVideoStatus = new();
        private readonly LinkLabel lnkYouTube = new();
        private readonly Label lblHint = new();
        private readonly Button btnClose = new();
        private readonly Button btnSkip = new();
        private readonly Button btnNext = new();
        private readonly System.Windows.Forms.Timer loadTimer = new() { Interval = LoadTimeoutMs };

        private bool videoStarted;          // the person pressed play inside the app
        private bool openedOnYouTube;       // ...or opened the video on YouTube
        private bool videoUnavailable;      // ...or it could not be loaded here, so nobody gets locked out
        private bool videoReady;

        public OnboardingForm(string email, bool replay = false)
        {
            this.email = email;
            this.replay = replay;

            Icon = AssetLoader.AppIcon;
            Text = replay ? "School OMR - Tutorial" : "Welcome to School OMR";
            StartPosition = FormStartPosition.CenterScreen;
            Size = new Size(UiHelper.Px(this, 1080), UiHelper.Px(this, 820));
            MinimumSize = new Size(UiHelper.Px(this, 820), UiHelper.Px(this, 640));
            Padding = new Padding(UiHelper.Px(this, 34));
            Font = new Font("Segoe UI", 10);
            BackColor = Color.FromArgb(240, 248, 255);
            BackgroundImage = AssetLoader.Load("bg.png");
            BackgroundImageLayout = ImageLayout.Stretch;
            DoubleBuffered = true;
            UiHelper.FitToScreen(this);

            BuildLayout();

            Shown += async (s, e) => await InitializeVideoAsync();
            FormClosed += (s, e) =>
            {
                loadTimer.Stop();
                loadTimer.Dispose();
                webView.Dispose();          // stops the video and its sound
            };
        }

        // ------------------------------------------------------------------ layout

        private void BuildLayout()
        {
            var card = new RoundedPanel
            {
                Dock = DockStyle.Fill,
                CornerRadius = UiHelper.Px(this, 26),
                Padding = new Padding(UiHelper.Px(this, 36), UiHelper.Px(this, 26), UiHelper.Px(this, 36), UiHelper.Px(this, 24))
            };

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 5, BackColor = Color.White };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // logo + app name
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // greeting + instruction
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100f));     // video (takes the rest, so it fits any screen)
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // hint + YouTube link
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));          // buttons

            // ----- logo + name -----
            var logo = new PictureBox
            {
                Size = new Size(UiHelper.Px(this, 76), UiHelper.Px(this, 76)),
                SizeMode = PictureBoxSizeMode.Zoom,
                Image = AssetLoader.Load("logo.png"),
                Margin = new Padding(0, 0, UiHelper.Px(this, 16), 0)
            };
            var names = new FlowLayoutPanel
            {
                AutoSize = true,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Margin = new Padding(0, UiHelper.Px(this, 12), 0, 0)
            };
            names.Controls.Add(new Label
            {
                Text = AppConfig.AppName,
                AutoSize = true,
                Font = new Font("Segoe UI", 20f, FontStyle.Bold),
                ForeColor = Color.FromArgb(15, 23, 42),
                Margin = Padding.Empty
            });
            names.Controls.Add(new Label
            {
                Text = "Examination Management System",
                AutoSize = true,
                ForeColor = Color.FromArgb(100, 116, 139),
                Margin = Padding.Empty
            });
            var header = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            header.Controls.Add(logo);
            header.Controls.Add(names);
            root.Controls.Add(header, 0, 0);

            // ----- greeting -----
            var greeting = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 1, Margin = Padding.Empty };
            greeting.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            UiHelper.AddRow(greeting, new Label
            {
                Text = replay ? "Tutorial" : "Hi, thank you for trying out my app.",
                AutoSize = true,
                Font = new Font("Segoe UI", 18f, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                Margin = new Padding(0, UiHelper.Px(this, 18), 0, UiHelper.Px(this, 4))
            });
            UiHelper.AddRow(greeting, new Label
            {
                Text = "Before getting started, watch this video to learn about the app (how to use it and all):",
                AutoSize = false,
                Dock = DockStyle.Fill,
                Height = UiHelper.Px(this, 48),
                Font = new Font("Segoe UI", 11f),
                ForeColor = Color.FromArgb(80, 80, 80),
                Margin = Padding.Empty
            });
            root.Controls.Add(greeting, 0, 1);

            // ----- video -----
            lblVideoStatus.Dock = DockStyle.Fill;
            lblVideoStatus.TextAlign = ContentAlignment.MiddleCenter;
            lblVideoStatus.ForeColor = Color.White;
            lblVideoStatus.BackColor = Color.FromArgb(30, 41, 59);
            lblVideoStatus.Font = new Font("Segoe UI", 12f);
            lblVideoStatus.Padding = new Padding(UiHelper.Px(this, 30));
            lblVideoStatus.Visible = false;

            webView.Dock = DockStyle.Fill;

            var videoHost = new Panel
            {
                Dock = DockStyle.Fill,
                BackColor = Color.Black,
                Margin = new Padding(0, UiHelper.Px(this, 6), 0, UiHelper.Px(this, 8))
            };
            videoHost.Controls.Add(webView);          // note: the status text is only shown INSTEAD of the video,
            videoHost.Controls.Add(lblVideoStatus);   // because a web view always paints on top of other controls
            root.Controls.Add(videoHost, 0, 2);

            // ----- hint + YouTube link -----
            lblHint.AutoSize = true;
            lblHint.ForeColor = Color.FromArgb(95, 99, 104);
            lblHint.Margin = new Padding(0, UiHelper.Px(this, 4), UiHelper.Px(this, 18), 0);

            lnkYouTube.Text = "Watch it on YouTube";
            lnkYouTube.AutoSize = true;
            lnkYouTube.LinkColor = Color.FromArgb(0, 150, 70);
            lnkYouTube.ActiveLinkColor = Color.FromArgb(0, 110, 50);
            lnkYouTube.Margin = new Padding(0, UiHelper.Px(this, 4), 0, 0);
            lnkYouTube.LinkClicked += (s, e) =>
            {
                OpenInBrowser(AppConfig.TutorialVideoUrl);
                openedOnYouTube = true;
                UpdateState();
            };
            bool validLink = AppConfig.TryGetYouTubeId(AppConfig.TutorialVideoUrl, out _);
            lnkYouTube.Visible = validLink;

            var hintRow = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true, Margin = Padding.Empty };
            hintRow.Controls.Add(lblHint);
            hintRow.Controls.Add(lnkYouTube);
            root.Controls.Add(hintRow, 0, 3);

            // ----- buttons: Close | Skip | Next (right-aligned) -----
            UiHelper.StyleButton(btnClose, "Close");
            UiHelper.StyleButton(btnSkip, "Skip");
            UiHelper.StyleButton(btnNext, "Next", primary: true);
            foreach (var b in new[] { btnClose, btnSkip, btnNext })
            {
                b.Font = new Font("Segoe UI", 11f);
                b.Padding = new Padding(UiHelper.Px(this, 22), UiHelper.Px(this, 6), UiHelper.Px(this, 22), UiHelper.Px(this, 6));
                b.Margin = new Padding(UiHelper.Px(this, 10), 0, 0, 0);
            }
            btnClose.Click += (s, e) => DialogResult = DialogResult.Cancel;
            btnSkip.Click += (s, e) => Finish();
            btnNext.Click += (s, e) => Finish();

            var buttons = new FlowLayoutPanel
            {
                AutoSize = true,
                Dock = DockStyle.Fill,
                FlowDirection = FlowDirection.RightToLeft,       // added Next, Skip, Close -> shows Close | Skip | Next
                WrapContents = false,
                Margin = new Padding(0, UiHelper.Px(this, 10), 0, 0)
            };
            buttons.Controls.Add(btnNext);
            if (!replay) buttons.Controls.Add(btnSkip);
            buttons.Controls.Add(btnClose);
            btnNext.Visible = !replay;
            root.Controls.Add(buttons, 0, 4);

            card.Controls.Add(root);
            Controls.Add(card);

            CancelButton = btnClose;       // Esc = Close
            UpdateState();
        }

        /// Skip or Next: remember that this account has seen the welcome screen, then carry on to the app.
        private void Finish()
        {
            if (!replay)
            {
                try { DatabaseHelper.MarkOnboardingCompleted(email); }
                catch { /* if this fails the screen simply shows again next time */ }
            }
            DialogResult = DialogResult.OK;
        }

        // ------------------------------------------------------------------ state

        private void UpdateState()
        {
            if (replay)
            {
                lblHint.Text = videoUnavailable ? "The video isn't available right now." : "";
                return;
            }

            bool canContinue = videoStarted || openedOnYouTube || videoUnavailable;
            btnNext.Enabled = canContinue;
            btnNext.BackColor = canContinue ? Color.FromArgb(0, 200, 80) : Color.FromArgb(226, 232, 240);
            btnNext.ForeColor = canContinue ? Color.White : Color.FromArgb(148, 163, 184);
            btnNext.Cursor = canContinue ? Cursors.Hand : Cursors.Default;

            lblHint.Text =
                videoStarted ? "\u2713 Thanks for watching! Press Next when you're ready." :
                openedOnYouTube ? "\u2713 Opened on YouTube. Press Next when you've watched it." :
                videoUnavailable ? "The video isn't available right now - you can continue." :
                "Press play on the video to enable Next.";
        }

        /// Replace the video with a message (not configured, offline, no WebView2 runtime ...). Never traps the user.
        private void ShowUnavailable(string message)
        {
            loadTimer.Stop();
            if (videoStarted) return;                 // it was already playing: leave it alone

            webView.Visible = false;
            lblVideoStatus.Text = message;
            lblVideoStatus.Visible = true;
            lblVideoStatus.BringToFront();
            videoUnavailable = true;
            UpdateState();
        }

        // ------------------------------------------------------------------ the video

        private async Task InitializeVideoAsync()
        {
            if (!AppConfig.TryGetYouTubeId(AppConfig.TutorialVideoUrl, out string videoId))
            {
                ShowUnavailable("The tutorial video isn't available yet." + Environment.NewLine + "You can continue to the app.");
                return;
            }

            try
            {
                // WebView2 needs a writable folder for its cache; Program Files is not writable, so use LocalAppData.
                string dataFolder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OMR_Form", "WebView2");
                var environment = await CoreWebView2Environment.CreateAsync(null, dataFolder);
                await webView.EnsureCoreWebView2Async(environment);

                CoreWebView2 core = webView.CoreWebView2;
                core.Settings.AreDefaultContextMenusEnabled = false;
                core.Settings.AreDevToolsEnabled = false;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.IsZoomControlEnabled = false;

                // Serve our little player page from a real https address: YouTube only plays embedded videos for
                // pages that have a proper origin (a page loaded from a string or file path gets "error 153").
                string folder = Path.Combine(AppContext.BaseDirectory, "Assets", "onboarding");
                core.SetVirtualHostNameToFolderMapping(VirtualHost, folder, CoreWebView2HostResourceAccessKind.Allow);

                core.WebMessageReceived += OnWebMessage;
                core.NavigationCompleted += (s, e) =>
                {
                    if (!e.IsSuccess) ShowUnavailable("The video couldn't be loaded inside the app." + Environment.NewLine +
                                                      "Check your internet connection, or watch it on YouTube with the link below.");
                };
                core.NewWindowRequested += (s, e) =>          // e.g. the YouTube logo inside the player
                {
                    e.Handled = true;
                    OpenInBrowser(e.Uri);
                };

                loadTimer.Tick += (s, e) =>
                {
                    if (!videoReady)
                        ShowUnavailable("The video is taking too long to load." + Environment.NewLine +
                                        "Check your internet connection, or watch it on YouTube with the link below.");
                };
                loadTimer.Start();

                core.Navigate($"https://{VirtualHost}/player.html?v={Uri.EscapeDataString(videoId)}");
            }
            catch (Exception)    // includes "WebView2 runtime is not installed"
            {
                ShowUnavailable("The video player isn't available on this computer." + Environment.NewLine +
                                "Watch the video on YouTube with the link below, then press Next.");
            }
        }

        private void OnWebMessage(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            string message;
            try { message = e.TryGetWebMessageAsString() ?? ""; }
            catch { return; }

            switch (message)
            {
                case "ready":
                    videoReady = true;
                    loadTimer.Stop();
                    break;
                case "playing":
                case "ended":
                    videoStarted = true;          // the person pressed play: that is "clicked on the video"
                    UpdateState();
                    break;
                default:
                    if (message.StartsWith("error"))
                        ShowUnavailable("The video couldn't be played inside the app." + Environment.NewLine +
                                        "Watch it on YouTube with the link below, then press Next.");
                    break;
            }
        }

        private static void OpenInBrowser(string url)
        {
            try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
            catch { /* no default browser: nothing more we can do */ }
        }
    }
}
