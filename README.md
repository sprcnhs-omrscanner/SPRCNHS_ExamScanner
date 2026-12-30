# School OMR - developer guide

A Windows desktop app for teachers: print answer sheets, scan the filled-in sheets (images or PDF),
score them against an answer key, record grades, and analyse the class.

| | |
|---|---|
| Language / UI | C# 14, .NET 10, Windows Forms (all screens are built in code, there are no designer files) |
| Target | `net10.0-windows10.0.19041.0` (Windows 10 2004+). The higher Windows target is needed for `Windows.Data.Pdf` |
| Image processing | OpenCvSharp4 (scanner) |
| PDF out / in | QuestPDF (answer sheets) / `Windows.Data.Pdf` (reading scanned PDFs) |
| Database | SQLite via `Microsoft.Data.Sqlite`, one local file |
| Tutorial video | WebView2 (`Microsoft.Web.WebView2`) playing a YouTube video |

## Build and run

1. Install the **.NET 10 SDK** and Visual Studio 2022+ with the *.NET desktop development* workload.
2. Open `OMR_Form.slnx` (or the `.csproj`), let NuGet restore, press **F5**.
3. The welcome-video screen needs the **WebView2 Runtime** (already on Windows 11 and up-to-date Windows 10) and internet.
   If either is missing the screen says so and lets the user continue; nobody is locked out.

Where things are stored on a user's PC (`%LocalAppData%\OMR_Form\`), run using Ctrl + R:

* `users.db` - the SQLite database (accounts, students, exams, results, grades, settings)
* `WebView2\` - browser cache for the tutorial video

**Sign-in for development:** on a brand-new database the app creates a demo account and demo data
(`DatabaseHelper.DefaultAdminEmail` / `DefaultAdminPassword`, see `Data/DatabaseHelper.Seed.cs`).
These credentials are written in the source: **remove or change them before giving the app to anyone.**

## Folder map

The folders organise the *files*. Namespaces are deliberately flat (`OMR_Form`, and `OMR_Form.Services`
for the scanner/maths code), so moving a file between folders never breaks a `using`.

```
OMR_Form/
├─ Program.cs                 entry point: database init -> sign-in loop -> welcome screen -> main window
├─ OMR_Form.csproj / .slnx    project + solution
├─ Assets/                    images copied next to the .exe (see below)
├─ Models/                    plain data types (records/classes), no logic that touches the UI or database
├─ Data/                      everything that talks to SQLite (one static partial class, split by area)
├─ Services/                  the "brains": scanner, sheet generator, grade maths, PDF reading, session/config
└─ UI/
   ├─ Forms/                  full screens
   ├─ Dialogs/                small pop-up windows
   ├─ Controls/               reusable custom controls
   └─ Helpers/                layout/image/scroll helpers shared by all screens
```

### `Assets/`
| File | Used for |
|---|---|
| `bg.png` | gradient background of sign-in, sign-up and welcome screens |
| `logo.png` | school seal on the welcome screen (smoothed 192 px copy of the app icon) |
| `favicon.ico` | app icon (taskbar, window corners, `.exe`) |
| `google_logo.png` | the (not yet functional) "Google" button on sign-in/sign-up |
| `onboarding/player.html` | tiny page hosting the YouTube player inside WebView2; it reports `ready / playing / ended / error:<code>` back to the app |

Everything in `Assets\**` is copied to the output folder by the csproj. Replace a file with the same name to re-skin the app.

### `Models/`
| File | Contains |
|---|---|
| `TermInfo.cs` | `TermInfo` - an academic term / school year |
| `ExamInfo.cs` | `ExamInfo` (a scanned exam **or** a manual assessment) and `ItemStat` (per-question result for item analysis) |
| `Student.cs` | `Student` (last/first/M.I., `Name` = "Last, First M.") and `StudentGradeRow` (one assessment as seen on a student's profile) |
| `GradingScheme.cs` | `SchemeComponent`, `GradingScheme` (weights per teacher/class), `RecordedScore` |
| `OmrResult.cs`, `QuestionResult.cs` | output of the scanner: per-question answer/status/correctness and the graded image |
| `GradeSummary.cs`, `ComponentResult.cs` | a student's weighted grade and its per-component breakdown |
| `StatsSummary.cs` | mean, median, mode(s), spread of a list of numbers |

### `Data/` - `DatabaseHelper` (`public static partial class`)
Every method opens its own short-lived connection; there is no shared state besides the file on disk.
One file per area, so a feature's queries are easy to find:

| File | Responsibility |
|---|---|
| `DatabaseHelper.cs` | connection helper, **all `CREATE TABLE`s**, `InitializeDatabase()` (the startup entry point) |
| `DatabaseHelper.Migrations.cs` | `HasColumn` / `EnsureColumn`, one-time conversions of data from older versions |
| `DatabaseHelper.Seed.cs` | demo admin account and demo data for an empty database |
| `DatabaseHelper.Users.cs` | register, log in (PBKDF2 hashes), welcome-screen flag |
| `DatabaseHelper.Terms.cs` | academic terms: list, create, rename, delete, set active |
| `DatabaseHelper.Exams.cs` | exams, manual assessments, answer keys, dependency counts |
| `DatabaseHelper.Students.cs` | student profiles, classes (grade + section) |
| `DatabaseHelper.Grades.cs` | grades the teacher records, recorded scores for the calculator |
| `DatabaseHelper.Results.cs` | saving scan results, results table, recycle bin (soft delete / restore / purge), item analysis |
| `DatabaseHelper.Schemes.cs` | grading weights (per teacher, optionally per class) |
| `DatabaseHelper.Settings.cs` | small key/value settings |

Tables: `Users, Terms, Exams, AnswerKeys, ExamResults, StudentAnswers, Students, StudentGrades, AppSettings, GradingSchemes, SchemeComponents`.

**Changing the schema.** Add the column to the `CREATE TABLE` (for new databases) *and* add an
`EnsureColumn(conn, "Table", "Column", "TYPE NOT NULL DEFAULT ...")` line in `InitializeDatabase()` (for databases that
already exist). Use the `HasColumn` check first if existing rows need a one-time update (see `Users.OnboardingCompleted`).

### `Services/`
| File | Responsibility |
|---|---|
| `AppConfig.cs` | developer settings. **`TutorialVideoUrl` is set here.** Also parses YouTube links |
| `AppSession.cs` | who is signed in, which academic term is active (+ `ActiveTermChanged` event) |
| `SheetGenerator.cs` | draws the printable A4 answer sheet with QuestPDF (corner markers, balanced columns, scale grows for short exams) |
| `OmrScanner.cs` | reads a scanned sheet: finds corners, straightens, finds the A-B-C-D rows, measures shading, grades it, draws the graded image |
| `PdfRasterizer.cs` | turns each page of a scanned PDF into an image (Windows' built-in PDF renderer) |
| `StudentScanService.cs` | scans one file (image or PDF page 1) for a chosen student |
| `ScanReport.cs` | plain-language notes for a scan result |
| `GradeCalculator.cs` | weighted grade from the weights and the recorded scores |
| `GradeMath.cs` | statistics, DepEd transmutation, number parsing |

### `UI/Forms/` (screens)
| File | Screen |
|---|---|
| `SignInForm.cs` / `SignUpForm.cs` | login and account creation |
| `OnboardingForm.cs` | welcome screen with the tutorial video (see "First-run welcome screen") |
| `MainForm.cs` | dashboard: sidebar navigation, term bar, quick-action cards |
| `StudentsForm.cs` | student cards (4/6/8 per row), search/filters, side panel for add / profile / grades / scanning |
| `AnswerKeyForm.cs` | **Answer Key & Sheet Generator**: enter the key, save the exam, print the sheet |
| `ScanForm.cs` | scan one sheet, a folder, or PDF pages; review results |
| `ResultsForm.cs` | scan results per exam, export CSV, recycle bin |
| `AnalyticsForm.cs` | class statistics, class record export, calculators |
| `GradingForm.cs` | Settings: grading weights and assessments |

### `UI/Dialogs/`
`AssessmentDialog` (add a manual assessment), `ItemAnalysisForm` (how each question performed), `ScanResultDialog`
(review a scan before saving it), `TypeToConfirmDialog` (type a word to confirm an irreversible action).

### `UI/Controls/`
`StudentCard` (Drive-style folder tile, custom-painted), `CardGridPanel` (lays the cards out, N per row),
`StudentFieldsControl` (the profile inputs + validation, shared by add and edit), `AddStudentPanel`,
`StudentDetailPanel` (profile + grades + scan), `BarChartPanel`, `RoundedPanel` (the white rounded "card").

### `UI/Helpers/`
| File | Responsibility |
|---|---|
| `UiHelper.cs` | `Px()` (design pixel -> screen pixel), `Row/Field/AddRow` auto-sizing layout helpers, `StyleButton`, `FitToScreen` |
| `AssetLoader.cs` | loads images from `Assets\` safely (returns null if missing), the shared app icon |
| `SmoothScroll.cs` | `SmoothPanel / SmoothFlowPanel / SmoothUserControl`: scroll containers whose scrollbar thumb scrolls live |

## How the main flows work

**Start-up** (`Program.cs`): `InitializeDatabase()` -> loop { `SignInForm` -> set `AppSession.TeacherEmail` ->
welcome screen if this email never finished it -> `MainForm` }. "Lock Program" in the sidebar sets
`MainForm.LockRequested`, which sends the loop back to the sign-in screen; closing the window with X exits the app.

### First-run welcome screen
* Flag: `Users.OnboardingCompleted`. New accounts start at 0. When the column was added to an existing database,
  all existing accounts were set to 1 (they are not "new").
* `OnboardingForm`: logo, greeting, the video playing inside the app, a "Watch it on YouTube" link, and **Close | Skip | Next**.
  * *Close* - just closes. Not remembered, so it shows again at the next sign-in.
  * *Skip* - remembered, never shown again.
  * *Next* - remembered. **Disabled until the viewer has pressed play** in the video (the player page posts
    `playing`). It also unlocks if the video cannot be loaded (offline / no WebView2 / link not set / 20 s timeout) or after
    the viewer opened it on YouTube, so no one is ever stuck.
* The sidebar item **Watch Tutorial** reopens it in replay mode (only a Close button, nothing is remembered).
* To test the first-run flow: sign up with a **new** email and sign in. To change the video: edit
  `AppConfig.TutorialVideoUrl`.
* How the video plays: WebView2 maps `https://appassets.example/` to `Assets\onboarding\` and loads `player.html`
  from it. The real https origin matters: YouTube refuses to play embedded videos for pages loaded from a string or
  `file://` ("error 153").

### Sheet generation <-> scanning (read this before changing either)
The scanner does not have a copy of the layout; it measures the sheet. What it relies on:

* four solid black 20 pt squares, centred 46 pt from the page edges (`SheetGenerator.AnchorSize`); the scanner warps the page to
  a fixed 2 px/pt picture using the squares' centres (`OmrScanner` constants `AnchorSpanXpt/YPt`)
* answers are circles with an outline, A-B-C-D left to right, evenly spaced; the bubble size can vary per sheet
  (the generator scales short exams up), so the scanner tries each plausible scale and keeps the one where the
  circles form exactly as many rows as the exam has questions
* rows are numbered column by column, top to bottom

Messy shading (two marks melted together, shading far outside the circle) is handled by a fallback in
`RebuildRowsFromGrid`: it takes the rows that were read cleanly, derives the grid, and reads the other rows from their grid
positions. If the rows still do not add up to the exam's item count the scan fails with a "please rescan" message instead
of grading from a wrong grid. Thresholds (`MarkedThreshold`, `FaintThreshold`) are properties at the top of `OmrScanner`.

### Grades
Recorded grades (`StudentGrades`) are always typed or explicitly applied by the teacher. "Auto-apply scanned scores" is
a setting that is **off** by default; when on, it fills only empty grades (or earlier auto grades). The computed grade uses
weights per component (`GradingSchemes` / `SchemeComponents`), per teacher with an optional per-class override, and
optional DepEd transmutation (`GradeMath.Transmute`).

## UI conventions (these prevent real bugs)

* **Dock order.** WinForms lays out docked controls from the *last added* to the *first added*, so add the `Fill` control first
  and the edge-docked ones after it (top bars last). Wrong order = controls hidden under others.
* **High DPI.** Never hard-code pixel sizes. Use `UiHelper.Px(this, n)` for sizes and prefer `UiHelper.Row/Field/AddRow`
  (auto-sizing flow/table layouts) so text never clips at 125-200% scaling.
* **Scrolling containers** should derive from `SmoothPanel` / `SmoothFlowPanel` / `SmoothUserControl`.
* **Buttons** go through `UiHelper.StyleButton` (turns off the `&` keyboard-shortcut behaviour, so "Scan & Check" shows the `&`).
* Anything irreversible asks for confirmation; permanent deletes use `TypeToConfirmDialog`.

## Known limitations / ideas

* No automated tests. The scanner's behaviour was checked offline with a Python re-implementation on real and synthetic sheets.
* Student numbers (LRN bubbles) are not read from the sheet yet; students are matched by typed LRN, file name, or by scanning from their profile.
* A sheet scanned upside down cannot be told apart (the four corner squares are identical).
* The "Google" sign-in button is a placeholder.
* Hard-coded demo credentials (see above).
