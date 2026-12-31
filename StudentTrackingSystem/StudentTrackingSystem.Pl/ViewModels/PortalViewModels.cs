using StudentTrackingSystem.DAL.Data.Contexts;

namespace StudentTrackingSystem.Pl.ViewModels
{
    /// <summary>School-wide figures, all read from the database. Nothing here is hardcoded.</summary>
    public class PortalStats
    {
        public int Students { get; set; }
        public int Teachers { get; set; }
        public int Subjects { get; set; }
        public int Grades { get; set; }
        public int Assignments { get; set; }
        public int Submissions { get; set; }
        public int GradedSubmissions { get; set; }
        public int AttendanceRecords { get; set; }
        public int PresentRecords { get; set; }
        public int Quizzes { get; set; }

        public int AttendanceRate => AttendanceRecords == 0
            ? 0
            : (int)Math.Round(PresentRecords * 100.0 / AttendanceRecords);
    }

    public class GradeRow
    {
        public string Name { get; set; } = string.Empty;
        public int Students { get; set; }
        public int Subjects { get; set; }
        public int Assignments { get; set; }
        public int AttendanceRate { get; set; }
    }

    public class SubjectRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Grade { get; set; } = string.Empty;
        public string Teacher { get; set; } = "Not assigned";
        public int Students { get; set; }
        public int Assignments { get; set; }
    }

    public class TeacherRow
    {
        public string Name { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
    }

    public class AssignmentRow
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Grade { get; set; } = string.Empty;
        public string Teacher { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public int TotalMarks { get; set; }
        public int Expected { get; set; }
        public int Submitted { get; set; }
        public int Graded { get; set; }
        public bool IsOpen => DueDate.Date >= DateTime.Today;
    }

    public class QuizRow
    {
        public string Name { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public string Grade { get; set; } = string.Empty;
        public int Questions { get; set; }
        public int TotalMarks { get; set; }
        public DateTime StartTime { get; set; }
        public DateTime EndTime { get; set; }
        public bool IsActive { get; set; }
    }

    public class AttendanceDayRow
    {
        public DateTime Date { get; set; }
        public int Present { get; set; }
        public int Total { get; set; }
        public int Rate => Total == 0 ? 0 : (int)Math.Round(Present * 100.0 / Total);
    }

    public class ActivityRow
    {
        public string Icon { get; set; } = "bi-dot";
        public string Text { get; set; } = string.Empty;
        public string When { get; set; } = string.Empty;
        public DateTime SortKey { get; set; }
    }

    public class LandingViewModel
    {
        public PortalStats Stats { get; set; } = new();
        public bool DemoEnabled { get; set; }
        public List<AssignmentRow> Upcoming { get; set; } = new();
        public List<SubjectRow> Subjects { get; set; } = new();
    }

    public class SchoolTourViewModel
    {
        public PortalStats Stats { get; set; } = new();
        public List<GradeRow> Grades { get; set; } = new();
        public List<SubjectRow> Subjects { get; set; } = new();
        public List<TeacherRow> Teachers { get; set; } = new();
        public List<AssignmentRow> Assignments { get; set; } = new();
        public List<QuizRow> Quizzes { get; set; } = new();
        public List<AttendanceDayRow> AttendanceDays { get; set; } = new();
        public DateTime GeneratedAt { get; set; }
    }

    public class AdminDashboardViewModel
    {
        public string Name { get; set; } = string.Empty;
        public PortalStats Stats { get; set; } = new();
        public List<GradeRow> Grades { get; set; } = new();
        public List<ActivityRow> Activity { get; set; } = new();
        public int OpenAssignments { get; set; }
        public int AwaitingGrading { get; set; }
        public int ActiveQuizzes { get; set; }
    }

    public class SubmissionRow
    {
        public string Student { get; set; } = string.Empty;
        public string Assignment { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public DateTime? SubmittedAt { get; set; }
        public int TotalMarks { get; set; }
        public int? Marks { get; set; }
        public bool IsGraded { get; set; }
    }

    public class TeacherDashboardViewModel
    {
        public string Name { get; set; } = string.Empty;
        public string SubjectName { get; set; } = string.Empty;
        public int Students { get; set; }
        public int Assignments { get; set; }
        public int OpenAssignments { get; set; }
        public int Submitted { get; set; }
        public int AwaitingGrading { get; set; }
        public int Graded { get; set; }
        public int AttendanceRate { get; set; }
        public int Quizzes { get; set; }
        public List<AssignmentRow> AssignmentList { get; set; } = new();
        public List<SubmissionRow> ToGrade { get; set; } = new();
        public List<GradeRow> Grades { get; set; } = new();
    }

    public class StudentWorkRow
    {
        public string Title { get; set; } = string.Empty;
        public string Subject { get; set; } = string.Empty;
        public DateTime DueDate { get; set; }
        public int TotalMarks { get; set; }
        public bool IsSubmitted { get; set; }
        public bool IsGraded { get; set; }
        public int? Marks { get; set; }
        public string Status { get; set; } = string.Empty;
        public string StatusClass { get; set; } = "bg-secondary";
    }

    public class StudentDashboardViewModel
    {
        public string Name { get; set; } = string.Empty;
        public string Grade { get; set; } = string.Empty;
        public int Assignments { get; set; }
        public int Submitted { get; set; }
        public int Pending { get; set; }
        public int Graded { get; set; }
        public int AveragePercent { get; set; }
        public int AttendanceRate { get; set; }
        public int DaysPresent { get; set; }
        public int DaysRecorded { get; set; }
        public int QuizzesAvailable { get; set; }
        public List<StudentWorkRow> Upcoming { get; set; } = new();
        public List<StudentWorkRow> GradedWork { get; set; } = new();
        public List<StudentWorkRow> Missed { get; set; } = new();
    }
}
