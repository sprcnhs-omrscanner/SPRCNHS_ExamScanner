using OMR_Form.Services;

namespace OMR_Form
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            ApplicationConfiguration.Initialize();
            DatabaseHelper.InitializeDatabase();

            while (true)
            {
                using var loginForm = new SignInForm();
                if (loginForm.ShowDialog() != DialogResult.OK)
                    break;                                   // login window closed -> exit app

                AppSession.TeacherEmail = loginForm.LoggedInEmail;   // grading weights are saved per teacher

                // First time this email signs in: welcome screen with the tutorial video before the dashboard.
                // (Close = see it again next time. Skip / Next = never again.)
                if (!DatabaseHelper.HasCompletedOnboarding(loginForm.LoggedInEmail))
                {
                    using var welcome = new OnboardingForm(loginForm.LoggedInEmail);
                    welcome.ShowDialog();
                }

                using var mainForm = new MainForm(loginForm.LoggedInEmail);
                Application.Run(mainForm);

                // "Lock Program" -> back to login. Closing the main window with X -> exit app.
                if (!mainForm.LockRequested)
                    break;
            }
        }
    }
}
