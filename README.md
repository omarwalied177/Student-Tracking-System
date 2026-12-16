# Student Tracking System

A school portal built with ASP.NET Core MVC and Entity Framework Core: students, parents, subjects, assignments with file submissions, grading, attendance and quizzes, behind role-based sign-in.

<!-- demo-link -->
<!-- screenshots -->

## What it does

| Role | Can do |
| --- | --- |
| Administrator | Manage students, teachers, subjects, grades and accounts; see the whole school on one dashboard |
| Teacher | See their students, create assignments with an attached file, collect submissions, grade them, record attendance, run quizzes |
| Student | See the assignments for their grade, upload a submission, see marks and feedback, take quizzes |

Accounts, roles and passwords use ASP.NET Identity. Passwords are hashed by Identity; the app never stores them itself.

## Stack

- ASP.NET Core MVC on .NET 8, Razor views with Bootstrap 5
- Entity Framework Core with SQL Server migrations, plus a SQLite profile for the demo
- ASP.NET Identity for authentication and role authorization
- Serilog for logging
- xUnit-ready solution split into `Pl` (web), `BLL` (business logic and repositories), `DAL` (entities, DbContext, migrations)

## Run it in one command

The demo profile needs no database server and no configuration. It creates a SQLite file, applies the schema and fills a synthetic school on first start:

```bash
git clone https://github.com/omarwalied177/Student-Tracking-System.git
cd Student-Tracking-System/StudentTrackingSystem
dotnet run --project StudentTrackingSystem.Pl
```

Open the URL that `dotnet run` prints and sign in with one of the demo accounts below.

### Demo accounts

| Role | Email | Password |
| --- | --- | --- |
| Administrator | `admin@demo.school` | `Demo@12345` |
| Teacher | `sara.hassan@demo.school` | `Demo@12345` |
| Student | `student1@demo.school` | `Demo@12345` |

All of it is invented: three grades, four subjects, four teachers, twenty students with parents, six assignments, submissions with marks, and twelve school days of attendance. Set `SeedDemo:Enabled` to `false` to start with an empty database instead.

## Use SQL Server instead

The app runs on SQL Server when a connection string is present. Nothing is committed:

```bash
cd StudentTrackingSystem/StudentTrackingSystem.Pl

dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=.;Database=StudentTrackingSystem;Trusted_Connection=True;TrustServerCertificate=True;"
dotnet user-secrets set "Database:Provider" "SqlServer"
dotnet user-secrets set "SeedAdmin:Email" "you@example.com"
dotnet user-secrets set "SeedAdmin:Password" "a-strong-password"

dotnet ef database update --project ../StudentTrackingSystem.DAL --startup-project .
dotnet run
```

`appsettings.example.json` lists every key and the environment-variable form of each one. The app refuses to start without a connection string when the provider is SQL Server, instead of silently using a local default.

## Configuration

| Key | Purpose |
| --- | --- |
| `Database:Provider` | `Sqlite` (demo, default when no connection string is set) or `SqlServer` |
| `ConnectionStrings:DefaultConnection` | SQL Server connection string. Never committed |
| `SeedDemo:Enabled` | `true` by default. Set `false` to skip the synthetic school |
| `SeedDemo:Password` | Password given to the seeded demo accounts |
| `SeedAdmin:Email`, `SeedAdmin:Password` | The first administrator, created only when both are set |
| `MailSettings:*` | SMTP account used for the password-reset email. Optional; nothing else needs it |
| `FileStorage:RootPath` | Where uploads are stored. Defaults to `App_Data/uploads`, outside `wwwroot` |

## Security notes

- No credentials in the repository. Configuration comes from user-secrets or environment variables, and `appsettings.example.json` documents the shape.
- Uploads are validated (pdf, doc, docx, ppt, pptx, xls, xlsx, txt, png, jpg, jpeg, 10 MB), renamed to a generated name, stored outside `wwwroot`, and served only through authorized actions. A student can only download their own submission.
- Profile images accept png, jpg, jpeg or webp up to 5 MB.
- No account with a known password is created unless `SeedAdmin` is configured.
- Controllers are role-restricted: the teacher directory and role screen are Admin only, the student list and attendance are Admin and Teacher, and anonymous requests are redirected to sign-in.
- Anti-forgery tokens on the forms that change data.

## Project layout

```
StudentTrackingSystem/
├── StudentTrackingSystem.Pl     web project: controllers, views, wwwroot, DI setup
├── StudentTrackingSystem.BLL    business logic: repositories, unit of work, services
└── StudentTrackingSystem.DAL    data: entities, AppDbContext, migrations, demo seeder
```

## What is not here yet

- No automated tests yet.
- No licence file.
- Quizzes work but are the least finished area: no timer enforcement on the server, and no question bank import.
