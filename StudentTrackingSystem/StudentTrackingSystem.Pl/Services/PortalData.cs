using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data.Models;
using StudentTrackingSystem.DAL.Models;
using StudentTrackingSystem.Pl.ViewModels;

namespace StudentTrackingSystem.Pl.Services
{
    /// <summary>
    /// Reads the school out of the database for the public pages and the three dashboards.
    /// Every figure shown in the interface comes from here, so no page carries a made-up number.
    /// </summary>
    public class PortalData
    {
        private readonly AppDbContext _db;

        public PortalData(AppDbContext db) => _db = db;

        public PortalStats GetStats()
        {
            return new PortalStats
            {
                Students = _db.Students.Count(),
                Teachers = _db.Teatchers.Count(),
                Subjects = _db.Subjects.Count(),
                Grades = _db.Grades.Count(),
                Assignments = _db.Assignments.Count(),
                Submissions = _db.StudentAssignments.Count(s => s.IsSubmitted),
                GradedSubmissions = _db.StudentAssignments.Count(s => s.IsGraded),
                AttendanceRecords = _db.Attendances.Count(),
                PresentRecords = _db.Attendances.Count(a => a.IsPresent),
                Quizzes = _db.Quizzes.Count()
            };
        }

        public List<GradeRow> GetGrades()
        {
            var attendance = _db.Attendances
                .Include(a => a.Student)
                .GroupBy(a => a.Student!.Grade)
                .Select(g => new { Grade = g.Key, Present = g.Count(a => a.IsPresent), Total = g.Count() })
                .ToList();

            return _db.Grades
                .OrderBy(g => g.Name)
                .ToList()
                .Select(g => new GradeRow
                {
                    Name = g.Name,
                    Students = _db.Students.Count(s => s.Grade == g.Name),
                    Subjects = _db.Subjects.Count(s => s.GradeId == g.Id),
                    Assignments = _db.Assignments.Count(a => a.GradeId == g.Id),
                    AttendanceRate = Rate(attendance.FirstOrDefault(a => a.Grade == g.Name)?.Present ?? 0,
                                          attendance.FirstOrDefault(a => a.Grade == g.Name)?.Total ?? 0)
                })
                .ToList();
        }

        public List<SubjectRow> GetSubjects()
        {
            var subjects = _db.Subjects.Include(s => s.Grade).Include(s => s.Teatchers).OrderBy(s => s.Name).ToList();
            var assignmentCounts = _db.Assignments.GroupBy(a => a.SubjectId)
                .Select(g => new { SubjectId = g.Key, Count = g.Count() }).ToDictionary(x => x.SubjectId, x => x.Count);
            var studentCounts = _db.Students
                .GroupBy(s => s.Grade)
                .Select(g => new { Grade = g.Key, Count = g.Count() })
                .ToDictionary(x => x.Grade, x => x.Count);

            return subjects.Select(s => new SubjectRow
            {
                Id = s.Id,
                Name = s.Name,
                Grade = s.Grade?.Name ?? "Unassigned",
                Teacher = s.Teatchers.FirstOrDefault()?.FullName ?? "Not assigned",
                Students = s.Grade != null && studentCounts.TryGetValue(s.Grade.Name, out var sc) ? sc : 0,
                Assignments = assignmentCounts.TryGetValue(s.Id, out var ac) ? ac : 0
            }).ToList();
        }

        public List<TeacherRow> GetTeachers()
        {
            return _db.Teatchers
                .Include(t => t.Subject)
                .OrderBy(t => t.FullName)
                .Select(t => new TeacherRow
                {
                    Name = t.FullName,
                    Subject = t.Subject != null ? t.Subject.Name : "Not assigned",
                    Email = t.Email
                })
                .ToList();
        }

        public List<AssignmentRow> GetAssignments()
        {
            var assignments = _db.Assignments
                .Include(a => a.Subject)
                .Include(a => a.Grade)
                .OrderBy(a => a.DueDate)
                .ToList();

            var submissions = _db.StudentAssignments
                .GroupBy(s => s.AssignmentId)
                .Select(g => new
                {
                    AssignmentId = g.Key,
                    Expected = g.Count(),
                    Submitted = g.Count(x => x.IsSubmitted),
                    Graded = g.Count(x => x.IsGraded)
                })
                .ToDictionary(x => x.AssignmentId, x => x);

            var teacherNames = _db.Users.ToDictionary(u => u.Id, u => (u.FirstName + " " + u.LastName).Trim());

            return assignments.Select(a =>
            {
                submissions.TryGetValue(a.Id, out var sub);
                return new AssignmentRow
                {
                    Id = a.Id,
                    Title = a.Title ?? string.Empty,
                    Subject = a.Subject?.Name ?? "Unassigned",
                    Grade = a.Grade?.Name ?? "Unassigned",
                    Teacher = a.TeacherId != null && teacherNames.TryGetValue(a.TeacherId, out var name) && name.Length > 0
                        ? name
                        : "Not assigned",
                    DueDate = a.DueDate,
                    TotalMarks = a.TotalMarks,
                    Expected = sub?.Expected ?? 0,
                    Submitted = sub?.Submitted ?? 0,
                    Graded = sub?.Graded ?? 0
                };
            }).ToList();
        }

        public List<QuizRow> GetQuizzes()
        {
            return _db.Quizzes
                .Include(q => q.Subject)
                .Include(q => q.Grade)
                .OrderBy(q => q.StartTime)
                .Select(q => new QuizRow
                {
                    Name = q.Name,
                    Subject = q.Subject != null ? q.Subject.Name : "Unassigned",
                    Grade = q.Grade != null ? q.Grade.Name : "Unassigned",
                    Questions = q.Questions.Count,
                    TotalMarks = q.TotalMarks,
                    StartTime = q.StartTime,
                    EndTime = q.EndTime,
                    IsActive = q.IsActive
                })
                .ToList();
        }

        public List<AttendanceDayRow> GetAttendanceDays(int take = 12)
        {
            return _db.Attendances
                .GroupBy(a => a.Date)
                .Select(g => new { Date = g.Key, Present = g.Count(a => a.IsPresent), Total = g.Count() })
                .OrderByDescending(x => x.Date)
                .Take(take)
                .ToList()
                .OrderBy(x => x.Date)
                .Select(x => new AttendanceDayRow { Date = x.Date, Present = x.Present, Total = x.Total })
                .ToList();
        }

        public AdminDashboardViewModel BuildAdminDashboard(string userId)
        {
            var adminUser = _db.Users.FirstOrDefault(u => u.Id == userId);
            var stats = GetStats();
            var grades = GetGrades();
            var assignments = GetAssignments();

            // Recent activity is assembled from real rows: new submissions, new grades, new assignments.
            var activity = new List<ActivityRow>();

            var recentSubmissions = _db.StudentAssignments
                .Include(s => s.Assignment)
                .Where(s => s.IsSubmitted && s.SubmissionDate != null)
                .OrderByDescending(s => s.SubmissionDate)
                .Take(4)
                .ToList();
            var studentNames = _db.Students.ToDictionary(s => s.EmailAddress, s => s.FullName);

            foreach (var sub in recentSubmissions)
            {
                var student = sub.StudentId != null && _db.Users.FirstOrDefault(u => u.Id == sub.StudentId) is { } user
                    ? studentNames.TryGetValue(user.Email ?? string.Empty, out var fullName) ? fullName : (user.FirstName + " " + user.LastName).Trim()
                    : "A student";
                activity.Add(new ActivityRow
                {
                    Icon = "bi-journal-check",
                    Text = $"{student} submitted {sub.Assignment?.Title}",
                    When = Relative(sub.SubmissionDate),
                    SortKey = sub.SubmissionDate ?? DateTime.MinValue
                });
            }

            var recentGrades = _db.StudentAssignments
                .Include(s => s.Assignment)
                .Where(s => s.IsGraded && s.SubmissionDate != null)
                .OrderByDescending(s => s.SubmissionDate)
                .Take(2)
                .ToList();
            foreach (var graded in recentGrades)
            {
                activity.Add(new ActivityRow
                {
                    Icon = "bi-check2-circle",
                    Text = $"{graded.Assignment?.Title} graded: {graded.ObtainedMarks}/{graded.Assignment?.TotalMarks}",
                    When = Relative(graded.SubmissionDate),
                    SortKey = graded.SubmissionDate ?? DateTime.MinValue
                });
            }

            foreach (var created in _db.Assignments.OrderByDescending(a => a.CreatedAt).Take(2).ToList())
            {
                activity.Add(new ActivityRow
                {
                    Icon = "bi-journal-plus",
                    Text = $"Assignment created: {created.Title}",
                    When = Relative(created.CreatedAt),
                    SortKey = created.CreatedAt
                });
            }

            return new AdminDashboardViewModel
            {
                Name = adminUser == null ? "administrator" : (adminUser.FirstName + " " + adminUser.LastName).Trim(),
                Stats = stats,
                Grades = grades,
                Activity = activity.OrderByDescending(a => a.SortKey).Take(5).ToList(),
                OpenAssignments = assignments.Count(a => a.IsOpen),
                AwaitingGrading = _db.StudentAssignments.Count(s => s.IsSubmitted && !s.IsGraded),
                ActiveQuizzes = _db.Quizzes.Count(q => q.IsActive)
            };
        }

        public TeacherDashboardViewModel? BuildTeacherDashboard(string userId)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == userId);
            if (user == null) return null;

            var teacher = _db.Teatchers.Include(t => t.Subject).FirstOrDefault(t => t.Email == user.Email);
            if (teacher == null) return null;

            var subjectName = teacher.Subject?.Name ?? "Unassigned";
            var gradeNames = _db.Subjects.Where(s => s.Id == teacher.SubjectId)
                .Select(s => s.Grade!.Name).ToList();

            var myAssignments = _db.Assignments
                .Include(a => a.Subject)
                .Include(a => a.Grade)
                .Where(a => a.TeacherId == userId)
                .OrderBy(a => a.DueDate)
                .ToList();

            var assignmentIds = myAssignments.Select(a => a.Id).ToList();
            var submissions = _db.StudentAssignments
                .Where(s => assignmentIds.Contains(s.AssignmentId))
                .ToList();

            var gradeRows = gradeNames.Count == 0
                ? new List<GradeRow>()
                : GetGrades().Where(g => gradeNames.Contains(g.Name)).ToList();

            var students = gradeNames.Count == 0
                ? 0
                : _db.Students.Count(s => gradeNames.Contains(s.Grade));

            var attendance = gradeNames.Count == 0
                ? new List<Attendance>()
                : _db.Attendances.Include(a => a.Student).Where(a => gradeNames.Contains(a.Student!.Grade)).ToList();

            var studentNames = _db.Students.ToDictionary(s => s.EmailAddress, s => s.FullName);
            var userEmails = _db.Users.ToDictionary(u => u.Id, u => u.Email ?? string.Empty);

            var toGrade = submissions
                .Where(s => s.IsSubmitted && !s.IsGraded)
                .OrderByDescending(s => s.SubmissionDate)
                .Take(6)
                .Select(s =>
                {
                    var assignment = myAssignments.First(a => a.Id == s.AssignmentId);
                    var email = s.StudentId != null && userEmails.TryGetValue(s.StudentId, out var e) ? e : string.Empty;
                    return new SubmissionRow
                    {
                        Student = studentNames.TryGetValue(email, out var n) ? n : "A student",
                        Assignment = assignment.Title ?? string.Empty,
                        Subject = assignment.Subject?.Name ?? string.Empty,
                        SubmittedAt = s.SubmissionDate,
                        TotalMarks = assignment.TotalMarks,
                        Marks = s.ObtainedMarks,
                        IsGraded = s.IsGraded
                    };
                }).ToList();

            return new TeacherDashboardViewModel
            {
                Name = teacher.FullName,
                SubjectName = subjectName,
                Students = students,
                Assignments = myAssignments.Count,
                OpenAssignments = myAssignments.Count(a => a.DueDate.Date >= DateTime.Today),
                Submitted = submissions.Count(s => s.IsSubmitted),
                AwaitingGrading = submissions.Count(s => s.IsSubmitted && !s.IsGraded),
                Graded = submissions.Count(s => s.IsGraded),
                AttendanceRate = Rate(attendance.Count(a => a.IsPresent), attendance.Count),
                Quizzes = _db.Quizzes.Count(q => q.TeacherId == userId),
                AssignmentList = myAssignments.Select(a => new AssignmentRow
                {
                    Id = a.Id,
                    Title = a.Title ?? string.Empty,
                    Subject = a.Subject?.Name ?? string.Empty,
                    Grade = a.Grade?.Name ?? string.Empty,
                    Teacher = teacher.FullName,
                    DueDate = a.DueDate,
                    TotalMarks = a.TotalMarks,
                    Expected = submissions.Count(s => s.AssignmentId == a.Id),
                    Submitted = submissions.Count(s => s.AssignmentId == a.Id && s.IsSubmitted),
                    Graded = submissions.Count(s => s.AssignmentId == a.Id && s.IsGraded)
                }).ToList(),
                ToGrade = toGrade,
                Grades = gradeRows
            };
        }

        public StudentDashboardViewModel? BuildStudentDashboard(string userId)
        {
            var user = _db.Users.FirstOrDefault(u => u.Id == userId);
            if (user == null) return null;

            var student = _db.Students.FirstOrDefault(s => s.EmailAddress == user.Email);
            if (student == null) return null;

            var myAssignments = _db.StudentAssignments
                .Include(s => s.Assignment).ThenInclude(a => a!.Subject)
                .Where(s => s.StudentId == userId)
                .ToList();

            var attendance = _db.Attendances.Where(a => a.StudentId == student.Id).ToList();
            var quizzes = _db.Quizzes.Where(q => q.IsActive && q.Grade!.Name == student.Grade).ToList();

            var rows = myAssignments.Select(s => new StudentWorkRow
            {
                Title = s.Assignment?.Title ?? string.Empty,
                Subject = s.Assignment?.Subject?.Name ?? string.Empty,
                DueDate = s.Assignment?.DueDate ?? DateTime.Today,
                TotalMarks = s.Assignment?.TotalMarks ?? 0,
                IsSubmitted = s.IsSubmitted,
                IsGraded = s.IsGraded,
                Marks = s.ObtainedMarks,
                Status = s.IsGraded ? "Graded" : s.IsSubmitted ? "Submitted" : (s.Assignment?.DueDate ?? DateTime.Today).Date < DateTime.Today ? "Overdue" : "To do",
                StatusClass = s.IsGraded ? "bg-success" : s.IsSubmitted ? "bg-primary" : (s.Assignment?.DueDate ?? DateTime.Today).Date < DateTime.Today ? "bg-danger" : "bg-warning"
            }).ToList();

            var graded = rows.Where(r => r.IsGraded && r.Marks != null && r.TotalMarks > 0).ToList();
            var average = graded.Count == 0
                ? 0
                : (int)Math.Round(graded.Average(r => r.Marks!.Value * 100.0 / r.TotalMarks));

            return new StudentDashboardViewModel
            {
                Name = student.FullName,
                Grade = student.Grade,
                Assignments = rows.Count,
                Submitted = rows.Count(r => r.IsSubmitted),
                Pending = rows.Count(r => !r.IsSubmitted && r.DueDate.Date >= DateTime.Today),
                Graded = graded.Count,
                AveragePercent = average,
                AttendanceRate = Rate(attendance.Count(a => a.IsPresent), attendance.Count),
                DaysPresent = attendance.Count(a => a.IsPresent),
                DaysRecorded = attendance.Count,
                QuizzesAvailable = quizzes.Count,
                Upcoming = rows.Where(r => r.DueDate.Date >= DateTime.Today).OrderBy(r => r.DueDate).Take(4).ToList(),
                GradedWork = graded.OrderByDescending(r => r.DueDate).Take(4).ToList(),
                Missed = rows.Where(r => !r.IsSubmitted && r.DueDate.Date < DateTime.Today).OrderBy(r => r.DueDate).Take(3).ToList()
            };
        }

        private static int Rate(int present, int total) => total == 0 ? 0 : (int)Math.Round(present * 100.0 / total);

        private static string Relative(DateTime? when)
        {
            if (when == null) return string.Empty;
            var span = DateTime.Now - when.Value;
            if (span.TotalMinutes < 0)
            {
                var ahead = when.Value - DateTime.Now;
                if (ahead.TotalHours < 1) return "in a few minutes";
                if (ahead.TotalDays < 1) return $"in {(int)ahead.TotalHours} hours";
                return $"in {(int)ahead.TotalDays} days";
            }
            if (span.TotalMinutes < 1) return "just now";
            if (span.TotalMinutes < 60) return $"{(int)span.TotalMinutes} minutes ago";
            if (span.TotalHours < 24) return $"{(int)span.TotalHours} hours ago";
            if (span.TotalDays < 7) return $"{(int)span.TotalDays} days ago";
            return when.Value.ToString("d MMM yyyy");
        }
    }
}
