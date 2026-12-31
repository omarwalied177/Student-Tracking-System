# Security

What this application enforces today, where the code that proves it lives, and what is still open.
Written for a reader who wants to check the claims, not trust them.

## Access control (OWASP A01)

| Item | State | Where |
| --- | --- | --- |
| Every controller action carries a role attribute | Enforced | `[Authorize(Roles = ...)]` on every action in `StudentTrackingSystem.Pl/Controllers/`; the app-wide `[Authorize]` sits on each controller class |
| A teacher can only mark their own assignments | Enforced | `SchoolRules.GradeAsync` compares the submission's assignment `TeacherId` with the actor; admins pass |
| A teacher can only mark their own quizzes | Enforced | `SchoolRules.GradeQuizAsync` |
| A student can only download their own submission | Enforced | `AssignmentController.DownloadSubmission` returns `Forbid()` when the submission is not theirs |
| A student can only download material for their own grade | Enforced | `AssignmentController.DownloadAssignment` |
| A student can only open or submit a quiz for their own grade | Enforced | `QuizController.TakeQuiz`, `QuizController.SubmitQuiz`, `QuizController.StudentMayTakeAsync` |
| Enrolment and audit screens are admin-only | Enforced | `EnrollmentsController`, `AuditController` |
| Tests for the rules above | Enforced | `StudentTrackingSystem.Tests/SchoolRulesTests.cs` (grading ownership, admin override, quiz ownership) |

## Cryptography (A02)

| Item | State | Where |
| --- | --- | --- |
| Password hashing | Enforced | ASP.NET Core Identity's default PBKDF2 hasher, untouched: `Program.cs` `AddIdentity` with no custom hasher |
| No MD5, SHA1 or hand-rolled crypto | Enforced | No match for `MD5`, `SHA1`, `Rijndael` in the solution |
| HTTPS enforced | Enforced | `app.UseHttpsRedirection()`, `app.UseHsts()` with a 365-day max-age, `Program.cs` |

## Injection (A03)

| Item | State | Where |
| --- | --- | --- |
| No SQL built from strings | Enforced | No `FromSqlRaw`, `ExecuteSqlRaw` or `SqlQuery` in the solution; all queries are LINQ over EF Core |
| Antiforgery token on every state-changing request | Enforced | One global `AutoValidateAntiforgeryTokenAttribute` filter in `Program.cs`; a POST without a token is a 400 |
| Server-side model validation | Partial | `ModelState.IsValid` is checked in the account, assignment and attendance actions; `StudentDTO`, `AttendanceDTO` and `BatchAttendanceDTO` carry no DataAnnotations yet, so their fields are only checked in the action |

## Insecure design (A04)

| Item | State | Where |
| --- | --- | --- |
| Business rules live in the domain layer, not the controller | Enforced | `StudentTrackingSystem.BLL/Domain/SchoolRules.cs`: enrolment grade match, marks range, one attendance record per student per day, quiz window, single submission |
| The rules are tested | Enforced | `StudentTrackingSystem.Tests/SchoolRulesTests.cs`, 18 tests |

## Configuration (A05)

| Item | State | Where |
| --- | --- | --- |
| Content-Security-Policy, X-Content-Type-Options, Referrer-Policy, X-Frame-Options, Permissions-Policy | Enforced | Header middleware in `Program.cs`, before `UseStaticFiles` |
| Strict CSP without `unsafe-inline` | Open | The policy allows `unsafe-inline` for scripts and styles because several views carry inline `<script>` and `<style>` blocks. Removing it means moving those into files. Not deploy-blocking |
| HSTS | Enforced | 365 days, `IncludeSubDomains = false`, outside Development |
| No directory listing | Enforced | No `UseDirectoryBrowser` in `Program.cs` |
| No verbose errors in production | Enforced | `UseExceptionHandler("/Home/Error")` outside Development; no developer exception page registered |
| Cookie flags | Enforced | Sign-in cookie: httpOnly, `SameSite=Lax`, `Secure` outside Development, `__Host-` prefix in production. Antiforgery cookie: httpOnly, `SameSite=Strict`, `Secure` outside Development |
| Secrets outside the repository | Enforced | `appsettings.json` ships an empty connection string and mail password; the deploy supplies them as app settings |

## Authentication (A07)

| Item | State | Where |
| --- | --- | --- |
| Password policy | Enforced | 8 characters minimum, upper, lower, digit, non-alphanumeric: `Program.cs` |
| Lockout | Enforced | 5 failed attempts, 30-minute lockout: `Program.cs` |
| Session lifetime | Enforced | 1 day, sliding: `ConfigureApplicationCookie` |
| Rate limiting | Enforced | 10 sign-in attempts a minute per address (`[EnableRateLimiting("signin")]`), and 60 writes a minute per address for every other POST/PUT/PATCH/DELETE (global limiter) |
| Two-factor authentication for administrators | Open | Not implemented. Needs an enrolment screen and a recovery path. Not deploy-blocking for a demo site with one seeded admin, but it is the next item on the list |

## Integrity (A08)

| Item | State | Where |
| --- | --- | --- |
| No `Html.Raw` on user-supplied text | Enforced | No `Html.Raw` anywhere in `Views/`; Razor encodes by default |
| Uploads cannot be a program under a document name | Enforced | `UploadSignatures.Problem` checks the first bytes against the extension; a `.exe` renamed to `.pdf` is refused. Tests in `FileUploadTests.cs` |
| Upload size and type | Enforced | 10 MB and an extension allow-list (`FileStorageService.Validate`); 5 MB for photos (`ValidateImage`) |
| Uploads are not served as static files | Enforced | Stored under `App_Data/uploads`, outside `wwwroot`; served only through authorised actions, as `Content-Disposition: attachment`, with `nosniff` |

## Logging and monitoring (A09)

| Item | State | Where |
| --- | --- | --- |
| Every state change writes an audit line with actor, target and before/after | Partial | Grading, enrolment, attendance and submissions write through `AuditService`; student, teacher and subject create/edit/delete do not yet |
| Logs carry no passwords or tokens | Enforced | Serilog writes request paths and exceptions only; no form bodies are logged |
| Correlation id on errors | Open | Not implemented. The exception handler shows a generic page; a request id in the log line would make support easier |

## Server-side request forgery (A10)

| Item | State | Where |
| --- | --- | --- |
| Outbound requests restricted | Not applicable | The application makes no outbound HTTP calls. No `HttpClient` in the solution; mail goes through SMTP settings and SMS through Twilio with a configured account |

## Known limits

- The repository's history still contains the student files and photos that were removed from the working tree in commit `9001589`. They are reachable in the public history.
- Demo mode (`SeedDemo:Enabled`) seeds one-click demo accounts. A production deployment runs with it off.
- `.doc`, `.xls` and `.ppt` are legacy binary formats that are accepted by extension and signature; they are the weakest types in the allow-list.
