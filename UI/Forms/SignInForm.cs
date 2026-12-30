using System;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.Windows.Forms;

namespace OMR_Form
{
    public partial class SignInForm : Form
    {
        private Panel leftPanel;
        private Panel cardPanel;
        private PictureBox logo1;
        private PictureBox logo2;
        private Label lblTitle;
        private Label lblSubtitle;
        private Label lblLang;
        private Label lblTerms;
        private Label lblPlans;
        private Label lblContact;

        private Label lblSignIn;
        private Label lblWelcome;
        private Label lblEmail;
        private TextBox txtEmail;
        private Label lblPassword;
        private TextBox txtPassword;
        private LinkLabel lnkForgot;
        private Button btnSignIn;
        private LinkLabel lnkSignUp;
        public string LoggedInEmail { get; private set; } = "";
        public SignInForm()
        {
            Icon = AssetLoader.AppIcon;
            BuildUI();
        }

        private void BuildUI()
        {
            // Form settings
            this.Text = "Log in";
            this.Size = new Size(1440, 1024);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(240, 248, 255);
            this.DoubleBuffered = true;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackgroundImage = AssetLoader.Load("bg.png");
            this.BackgroundImageLayout = ImageLayout.Stretch;

            // ========== LEFT SIDE ==========
            leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 620,
                BackColor = Color.Transparent
            };
            this.Controls.Add(leftPanel);

            // Logos
            logo1 = new PictureBox
            {
                Size = new Size(110, 110),
                Location = new Point(120, 125),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = AssetLoader.Load("spraken_logo-removebg-preview.png")
            };
            leftPanel.Controls.Add(logo1);

            logo2 = new PictureBox
            {
                Size = new Size(110, 110),
                Location = new Point(265, 125),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = AssetLoader.Load("spraken_logo-removebg-preview.png")
            };
            leftPanel.Controls.Add(logo2);

            // Title
            lblTitle = new Label
            {
                Text = "Fast, Efficient, and Productive",
                Font = new Font("Segoe UI", 19, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                AutoSize = true,
                Location = new Point(80, 310)
            };
            leftPanel.Controls.Add(lblTitle);

            // Subtitle
            lblSubtitle = new Label
            {
                Text = "Scan, check, and manage your quizzes with\nease.",
                Font = new Font("Segoe UI", 14),
                ForeColor = Color.FromArgb(80, 80, 80),
                AutoSize = true,
                Location = new Point(80, 375)
            };
            leftPanel.Controls.Add(lblSubtitle);

            // Bottom links (moved down for 1024 height)
            lblLang = new Label
            {
                Text = "English (US)",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(40, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblLang);

            lblTerms = new Label
            {
                Text = "Terms",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(220, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblTerms);

            lblPlans = new Label
            {
                Text = "Plans",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(290, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblPlans);

            lblContact = new Label
            {
                Text = "Contact Us",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(350, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblContact);

            // ========== RIGHT SIDE CARD ==========
            cardPanel = new Panel
            {
                Size = new Size(460, 620),
                Location = new Point(780, 170),
                BackColor = Color.White
            };

            cardPanel.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (GraphicsPath path = RoundedRect(cardPanel.ClientRectangle, 28))
                {
                    cardPanel.Region = new Region(path);
                }
            };
            this.Controls.Add(cardPanel);

            // Soft shadow
            Panel shadow = new Panel
            {
                Size = new Size(464, 624),
                Location = new Point(783, 175),
                BackColor = Color.FromArgb(25, 0, 0, 0)
            };
            this.Controls.Add(shadow);
            shadow.SendToBack();

            int y = 50;

            // Header
            lblSignIn = new Label
            {
                Text = "Log in",
                Font = new Font("Segoe UI", 19, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblSignIn);
            y += 48;

            lblWelcome = new Label
            {
                Text = "Welcome back! Please Log in to continue.",
                Font = new Font("Segoe UI", 11),
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblWelcome);
            y += 55;

            // Email
            lblEmail = new Label
            {
                Text = "Email",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(60, 60, 60),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblEmail);
            y += 24;

            txtEmail = new TextBox
            {
                Size = new Size(370, 40),
                Location = new Point(45, y),
                Font = new Font("Segoe UI", 12),
                BorderStyle = BorderStyle.FixedSingle
            };
            cardPanel.Controls.Add(txtEmail);
            y += 58;

            // Password
            lblPassword = new Label
            {
                Text = "Password",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(60, 60, 60),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblPassword);
            y += 24;

            txtPassword = new TextBox
            {
                Size = new Size(370, 40),
                Location = new Point(45, y),
                Font = new Font("Segoe UI", 12),
                BorderStyle = BorderStyle.FixedSingle,
                UseSystemPasswordChar = true
            };
            cardPanel.Controls.Add(txtPassword);
            y += 38;

            // Forgot Password
            lnkForgot = new LinkLabel
            {
                Text = "Forgot password?",
                Font = new Font("Segoe UI", 9.5f),
                LinkColor = Color.FromArgb(0, 180, 80),
                ActiveLinkColor = Color.FromArgb(0, 140, 60),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lnkForgot);
            y += 52;

            // Log in button
            btnSignIn = new Button
            {
                Text = "Log in",
                Size = new Size(370, 50),
                Location = new Point(45, y),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 200, 80),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSignIn.FlatAppearance.BorderSize = 0;
            cardPanel.Controls.Add(btnSignIn);
            y += 68;

            // Don't have an account?
            lnkSignUp = new LinkLabel
            {
                Text = "Don't have an account? Sign Up",
                Font = new Font("Segoe UI", 10),
                LinkColor = Color.FromArgb(0, 180, 80),
                ActiveLinkColor = Color.FromArgb(0, 140, 60),
                AutoSize = true,
                Location = new Point(105, y)
            };

            // Automatically find the start index and length of "Sign Up"
            lnkSignUp.LinkArea = new LinkArea(lnkSignUp.Text.IndexOf("Sign Up"), "Sign Up".Length);

            cardPanel.Controls.Add(lnkSignUp);

            // Events
            btnSignIn.Click += BtnSignIn_Click;
            lnkSignUp.LinkClicked += LnkSignUp_LinkClicked;
            lnkForgot.LinkClicked += LnkForgot_LinkClicked;
        }

        private GraphicsPath RoundedRect(Rectangle bounds, int radius)
        {
            int diameter = radius * 2;
            GraphicsPath path = new GraphicsPath();
            path.AddArc(bounds.X, bounds.Y, diameter, diameter, 180, 90);
            path.AddArc(bounds.Right - diameter, bounds.Y, diameter, diameter, 270, 90);
            path.AddArc(bounds.Right - diameter, bounds.Bottom - diameter, diameter, diameter, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - diameter, diameter, diameter, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void BtnSignIn_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;

            if (string.IsNullOrWhiteSpace(email))
            {
                MessageBox.Show("Please enter your email.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Please enter your password.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            try
            {
                bool isValid = DatabaseHelper.ValidateLogin(email, password);

                if (isValid) // we can pass data for the next form if login is successful, and for username display, we can use the email as a unique identifier
                {
                    this.LoggedInEmail = email;          // save the email
                    this.DialogResult = DialogResult.OK; // tell Program.cs that login succeeded
                    this.Close();                        // close the login form properly
                }
                else
                {
                    MessageBox.Show("Invalid email or password.", "Login Failed",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void LnkSignUp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            this.Hide();                          // temporarily hide login

            using (var signUpForm = new SignUpForm())
            {
                signUpForm.ShowDialog();          // show Sign Up as a dialog
            }

            this.Show();                          // come back to login when Sign Up is closed
        }

        private void LnkForgot_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            MessageBox.Show("Forgot password feature coming soon.", "Info");
        }
    }
}