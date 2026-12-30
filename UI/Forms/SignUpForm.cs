using System;
using System.Drawing.Drawing2D;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace OMR_Form
{
    public class SignUpForm : Form
    {
        private Panel cardPanel = null!;
        private TextBox txtEmail = null!;
        private TextBox txtPassword = null!;
        private TextBox txtRepeat = null!;
        private CheckBox chkTerms = null!;
        private Button btnSignUp = null!;

        public SignUpForm()
        {
            Icon = AssetLoader.AppIcon;
            BuildUI();
            DatabaseHelper.InitializeDatabase();
        }

        private void BuildUI()
        {
            // Form settings
            this.Text = "Sign Up";
            this.Size = new Size(1440, 1024);
            this.StartPosition = FormStartPosition.CenterScreen;
            this.BackColor = Color.FromArgb(240, 248, 255);
            this.DoubleBuffered = true;
            this.FormBorderStyle = FormBorderStyle.FixedSingle;
            this.MaximizeBox = false;
            this.BackgroundImage = AssetLoader.Load("bg.png");
            this.BackgroundImageLayout = ImageLayout.Stretch;

            // left side
            Panel leftPanel = new Panel
            {
                Dock = DockStyle.Left,
                Width = 620,
                BackColor = Color.Transparent
            };
            this.Controls.Add(leftPanel);

            // Logos
            PictureBox logo1 = new PictureBox
            {
                Size = new Size(120, 120),
                Location = new Point(120, 125),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = AssetLoader.Load("spraken_logo-removebg-preview.png")
            };
            leftPanel.Controls.Add(logo1);

            PictureBox logo2 = new PictureBox
            {
                Size = new Size(120, 120),
                Location = new Point(265, 125),
                SizeMode = PictureBoxSizeMode.Zoom,
                BackColor = Color.Transparent,
                Image = AssetLoader.Load("spraken_logo-removebg-preview.png")
            };
            leftPanel.Controls.Add(logo2);

            // Title
            Label lblTitle = new Label
            {
                Text = "Fast, Efficient, and Productive",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                AutoSize = true,
                Location = new Point(80, 300)
            };
            leftPanel.Controls.Add(lblTitle);

            // Subtitle
            Label lblSubtitle = new Label
            {
                Text = "Scan, check, and manage your quizzes with\nease.",
                Font = new Font("Segoe UI", 14),
                ForeColor = Color.FromArgb(80, 80, 80),
                AutoSize = true,
                Location = new Point(80, 365)
            };
            leftPanel.Controls.Add(lblSubtitle);

            // Bottom links
            Label lblLang = new Label
            {
                Text = "English (US)",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(40, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblLang);

            Label lblTerms = new Label
            {
                Text = "Terms",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(220, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblTerms);

            Label lblPlans = new Label
            {
                Text = "Plans",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(290, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblPlans);

            Label lblContact = new Label
            {
                Text = "Contact Us",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(0, 180, 80),
                AutoSize = true,
                Location = new Point(350, 940),
                Cursor = Cursors.Hand
            };
            leftPanel.Controls.Add(lblContact);

            // right side - card
            cardPanel = new Panel
            {
                Size = new Size(460, 720),
                Location = new Point(780, 110),
                BackColor = Color.White
            };

            // Rounded corners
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
                Size = new Size(464, 724),
                Location = new Point(783, 115),
                BackColor = Color.FromArgb(25, 0, 0, 0)
            };
            this.Controls.Add(shadow);
            shadow.SendToBack();

            int y = 45;

            // Header
            Label lblSignUp = new Label
            {
                Text = "Sign Up",
                Font = new Font("Segoe UI", 18, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 30, 30),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblSignUp);

            y += 45;

            Label lblCreate = new Label
            {
                Text = "Create your account to get started.",
                Font = new Font("Segoe UI", 11),
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblCreate);

            y += 55;

            // Email
            Label lblEmail = new Label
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
                Size = new Size(370, 38),
                Location = new Point(45, y),
                Font = new Font("Segoe UI", 12),
                BorderStyle = BorderStyle.FixedSingle
            };
            cardPanel.Controls.Add(txtEmail);

            y += 55;

            // Password
            Label lblPassword = new Label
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
                Size = new Size(370, 38),
                Location = new Point(45, y),
                Font = new Font("Segoe UI", 12),
                BorderStyle = BorderStyle.FixedSingle,
                UseSystemPasswordChar = true
            };
            cardPanel.Controls.Add(txtPassword);

            y += 30;

            Label lblPassHint = new Label
            {
                Text = "Use 8 or more characters with a number & symbols",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.Gray,
                AutoSize = true,
                Location = new Point(40, y)
            };
            cardPanel.Controls.Add(lblPassHint);

            y += 38;

            // Repeat Password
            Label lblRepeat = new Label
            {
                Text = "Repeat Password",
                Font = new Font("Segoe UI", 10),
                ForeColor = Color.FromArgb(60, 60, 60),
                AutoSize = true,
                Location = new Point(45, y)
            };
            cardPanel.Controls.Add(lblRepeat);

            y += 24;

            txtRepeat = new TextBox
            {
                Size = new Size(370, 38),
                Location = new Point(45, y),
                Font = new Font("Segoe UI", 12),
                BorderStyle = BorderStyle.FixedSingle,
                UseSystemPasswordChar = true
            };
            cardPanel.Controls.Add(txtRepeat);

            y += 50;

            // Terms checkbox
            chkTerms = new CheckBox
            {
                Text = "I accept the ",
                Font = new Font("Segoe UI", 10),
                AutoSize = true,
                Location = new Point(45, y)
            };
            chkTerms.CheckedChanged += (s, e) =>
            {
                if (chkTerms.Checked)
                {
                    btnSignUp.Enabled = true;
                    btnSignUp.BackColor = Color.FromArgb(0, 200, 80);
                    btnSignUp.ForeColor = Color.White;
                }
                else
                {
                    btnSignUp.Enabled = false;
                    btnSignUp.BackColor = Color.FromArgb(180, 220, 190);
                    btnSignUp.ForeColor = Color.FromArgb(140, 140, 140);
                }
            };
            cardPanel.Controls.Add(chkTerms);

            LinkLabel lnkTerm = new LinkLabel
            {
                Text = "terms and conditions",
                Font = new Font("Segoe UI", 10),
                LinkColor = Color.FromArgb(0, 180, 80),
                ActiveLinkColor = Color.FromArgb(0, 140, 60),
                AutoSize = true,
                Location = new Point(chkTerms.Right - 6, y + 1)
            };
            cardPanel.Controls.Add(lnkTerm);

            y += 55;

            // Sign Up button
            btnSignUp = new Button
            {
                Text = "Sign Up",
                Size = new Size(370, 48),
                Location = new Point(45, y),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(0, 200, 80),
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 13, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnSignUp.FlatAppearance.BorderSize = 0;
            btnSignUp.Enabled = false;
            btnSignUp.BackColor = Color.FromArgb(180, 220, 190);
            btnSignUp.ForeColor = Color.FromArgb(140, 140, 140);
            cardPanel.Controls.Add(btnSignUp);

            y += 64;

            // Already have an account?
            string signInText = "Already have an account? Log in";
            LinkLabel lnkSignIn = new LinkLabel
            {
                Text = signInText,
                Font = new Font("Segoe UI", 10),
                LinkColor = Color.FromArgb(0, 180, 80),
                ActiveLinkColor = Color.FromArgb(0, 140, 60),
                AutoSize = true,
                Location = new Point(110, y)
            };
            lnkSignIn.LinkArea = new LinkArea(signInText.IndexOf("Log in"), "Log in".Length);
            cardPanel.Controls.Add(lnkSignIn);

            // Events
            btnSignUp.Click += BtnSignUp_Click;
            lnkSignIn.LinkClicked += LnkSignIn_LinkClicked;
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

        private void BtnSignUp_Click(object sender, EventArgs e)
        {
            string email = txtEmail.Text.Trim();
            string password = txtPassword.Text;
            string repeat = txtRepeat.Text;

            if (string.IsNullOrWhiteSpace(email))
            {
                MessageBox.Show("Please enter your email.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            if (!IsValidEmail(email))
            {
                MessageBox.Show("Please enter a valid email address.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtEmail.Focus();
                return;
            }

            if (string.IsNullOrWhiteSpace(password))
            {
                MessageBox.Show("Please enter a password.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            if (password.Length < 8)
            {
                MessageBox.Show("Password must be at least 8 characters.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            if (!HasNumberAndSymbol(password))
            {
                MessageBox.Show("Password must contain at least one number and one symbol.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtPassword.Focus();
                return;
            }

            if (password != repeat)
            {
                MessageBox.Show("Passwords do not match.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                txtRepeat.Focus();
                return;
            }

            if (!chkTerms.Checked)
            {
                MessageBox.Show("You must accept the terms to continue.", "Validation",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            try
            {
                if (DatabaseHelper.EmailExists(email))
                {
                    MessageBox.Show("This email is already registered.", "Sign Up",
                        MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                bool success = DatabaseHelper.RegisterUser(email, password);

                if (success)
                {
                    MessageBox.Show("Account created successfully!\nYou can now sign in.", "Success",
                        MessageBoxButtons.OK, MessageBoxIcon.Information);

                    txtEmail.Clear();
                    txtPassword.Clear();
                    txtRepeat.Clear();
                    chkTerms.Checked = false;
                }
                else
                {
                    MessageBox.Show("Failed to create account. Please try again.", "Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error:\n" + ex.Message, "Error",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private bool IsValidEmail(string email)
        {
            try
            {
                var addr = new System.Net.Mail.MailAddress(email);
                return addr.Address == email;
            }
            catch
            {
                return false;
            }
        }

        private bool HasNumberAndSymbol(string password)
        {
            bool hasNumber = false;
            bool hasSymbol = false;

            foreach (char c in password)
            {
                if (char.IsDigit(c)) hasNumber = true;
                else if (!char.IsLetterOrDigit(c)) hasSymbol = true;
            }

            return hasNumber && hasSymbol;
        }

        private void LnkSignIn_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            this.DialogResult = DialogResult.Cancel;   // or just this.Close();
            this.Close();
        }
    }
}