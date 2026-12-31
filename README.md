# Student Tracking System

A school portal built with ASP.NET Core MVC and Entity Framework Core: students, parents, subjects, assignments with file submissions, grading, attendance and quizzes, behind role-based sign-in.

**Live demo:** not published yet. The deployment blueprint is `render.yaml` at the repository root; the section [Deploying](#deploying) covers it.

## What it does

| Role | Can do |
| --- | --- |
| Administrator | Manage students, teachers, subjects, grades and accounts; see the whole school on one dashboard; enrol students in subjects; read the audit trail |
| Teacher | See their students, create assignments with an attached file, collect submissions, grade them, record attendance, run quizzes |
| Student | See the assignments for their grade, upload a submission, see marks and feedback, take quizzes |

Accounts, roles and passwords use ASP.NET Identity. Passwords are hashed by Identity; the app never stores them itself.

## The rules the app enforces

These are not suggestions in the views: they live in one service, `BLL/Domain/SchoolRules.cs`, and a controller cannot get around them.

- **Enrolment.** A student can only be enrolled in a subject taught in their own grade, and only once. A unique index in the database backs the second half.
- **Grading.** Marks fall between zero and the assignment total, and work that was not handed in cannot be marked. A re-mark keeps the previous value in the audit trail.
- **Attendance.** One record per student per day; a second save corrects the first rather than adding a duplicate, and a day that has not happened yet is refused.
- **Quizzes.** Multiple choice is scored on the server against the stored correct option, essay answers wait for a teacher, the open and close window is enforced server-side, and a student can submit once.
- **Audit trail.** Every one of those actions writes an entry with the actor, the action, the record and a plain-text description, saved in the same transaction as the change itself.

`StudentTrackingSystem.Tests` holds 14 tests, one for each rule and each way of breaking it:

```bash
dotnet test StudentTrackingSystem.Tests
```

## Stack

- ASP.NET Core MVC on .NET 8, Razor views with Bootstrap 5
- Entity Framework Core with SQL Server migrations, plus a SQLite profile for the demo
- ASP.NET Identity for authentication and role authorization
- Serilog for logging
- Solution split into `Pl` (web), `BLL` (business logic and repositories) and `DAL` (entities, DbContext, migrations). There is no test project yet.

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

All of it is invented: four grades, eight subjects and teachers, thirty-two students with parents, ten assignments, submissions with marks, three quizzes and twenty school days of attendance. Photographs are a single neutral placeholder: no real person's picture ships with the demo. Set `SeedDemo:Enabled` to `false` to start with an empty database instead.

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
├── StudentTrackingSystem.BLL    business logic: repositories, unit of work, the rule service, the audit service
├── StudentTrackingSystem.DAL    data: entities, AppDbContext, migrations, demo seeder
└── StudentTrackingSystem.Tests  xUnit tests for the rules above
```

## Deploying

The repository carries a `Dockerfile` and a `render.yaml` blueprint, so a free Render web service needs no
configuration beyond connecting the repository:

1. In Render, choose **New > Blueprint** and point it at this repository. It reads `render.yaml`.
2. Deploy. The container listens on the port the host provides, and the demo school seeds itself on first start.
3. Put the resulting URL at the top of this file under **Live demo**.

The free instance sleeps after a period without traffic, so the first request after a pause takes about half a
minute. That is the host, not the app.

On a host with an ephemeral disk the SQLite file is rebuilt on every deploy and restart. The demo school is
synthetic, so that costs nothing. For data that must survive a restart, set `Database__Provider` to `SqlServer`
and supply `ConnectionStrings__DefaultConnection`; the app refuses to start without it rather than falling back
silently.

## What is not here yet

- No licence file.
- No question bank import for quizzes.
- The audit trail is written and queryable in the database, but it has no screen of its own yet.
