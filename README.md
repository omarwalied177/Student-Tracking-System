# Student-Tracking-System

ASP.NET Core MVC (.NET 8) application for tracking students, subjects, assignments, attendance and quizzes. Solution layout: `StudentTrackingSystem.Pl` (web), `StudentTrackingSystem.BLL` (business logic), `StudentTrackingSystem.DAL` (EF Core data access).

## Configuration

No credentials are stored in this repository. The application reads its connection string and mail settings from configuration that stays local:

```bash
cd StudentTrackingSystem/StudentTrackingSystem.Pl

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.;Database=StudentTrackingSystem;Trusted_Connection=True;TrustServerCertificate=True;"
dotnet user-secrets set "MailSettings:Email" "you@example.com"
dotnet user-secrets set "MailSettings:Password" "your-gmail-app-password"
```

The first administrator is seeded from `SeedAdmin:Email` and `SeedAdmin:Password` (`dotnet user-secrets set "SeedAdmin:Email" "you@example.com"`). With neither set, no administrator is created, so a fresh clone has no account with a known password.

The same keys work as environment variables (`ConnectionStrings__DefaultConnection`, `MailSettings__Email`, `MailSettings__Password`), which is what a host uses. `appsettings.example.json` shows every key and its expected shape. The app refuses to start without a connection string instead of falling back to a default.

## Uploaded files

Uploads never go into `wwwroot`. They are stored under `App_Data/uploads/<folder>` (configurable with `FileStorage:RootPath`) and served only through the authorized actions `Assignment/DownloadAssignment` and `Assignment/DownloadSubmission`. Accepted types are pdf, doc, docx, ppt, pptx, xls, xlsx, txt, png, jpg and jpeg, up to 10 MB; the client file name is discarded and replaced with a generated one. `App_Data/samples/sample-submission.pdf` is a synthetic file for trying the upload flow.

## Run locally

```bash
cd StudentTrackingSystem
dotnet ef database update --project StudentTrackingSystem.DAL --startup-project StudentTrackingSystem.Pl
dotnet run --project StudentTrackingSystem.Pl
```

The database is created and seeded on startup. No account is created unless `SeedAdmin:Email` and `SeedAdmin:Password` are set.
