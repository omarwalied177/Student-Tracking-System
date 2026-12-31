using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using StudentTrackingSystem.BLL.Domain;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data.Models;
using StudentTrackingSystem.DAL.Models;
using Xunit;

namespace StudentTrackingSystem.Tests;

/// <summary>
/// Each test builds a small school in a throwaway SQLite database and then tries to break a rule.
/// The rules are the product here: a subject from another grade, marks above the total, a second
/// attendance record for the same day, a quiz submitted twice.
/// </summary>
public sealed class SchoolRulesTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly AppDbContext _db;
    private readonly AuditService _audit;
    private readonly SchoolRules _rules;

    private readonly Grade _grade10 = new() { Name = "Grade 10" };
    private readonly Grade _grade11 = new() { Name = "Grade 11" };
    private readonly Subject _math;
    private readonly Subject _physics;
    private readonly Student _student;
    private readonly Assignment _assignment;
    private readonly StudentAssignment _submission;

    public SchoolRulesTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        // The fixture is a scratch database for the rule services; the identity rows behind a couple of
        // foreign keys are not what these tests are about.
        using (var pragma = _connection.CreateCommand())
        {
            pragma.CommandText = "PRAGMA foreign_keys = OFF";
            pragma.ExecuteNonQuery();
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection().Build();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_connection).LogTo(Console.WriteLine, Microsoft.Extensions.Logging.LogLevel.Information).EnableSensitiveDataLogging().Options, config);
        _db.Database.EnsureCreated();

        // The two actors the tests sign in as. Submissions and quizzes carry real foreign keys to them.
        _db.Users.AddRange(
            new AppUser { Id = "user-1", UserName = "test.student@demo.school", NormalizedUserName = "TEST.STUDENT@DEMO.SCHOOL", Email = "test.student@demo.school", NormalizedEmail = "TEST.STUDENT@DEMO.SCHOOL", FirstName = "Test", LastName = "Student" },
            new AppUser { Id = "teacher-1", UserName = "teacher@demo.school", NormalizedUserName = "TEACHER@DEMO.SCHOOL", Email = "teacher@demo.school", NormalizedEmail = "TEACHER@DEMO.SCHOOL", FirstName = "Test", LastName = "Teacher" },
            new AppUser { Id = "admin-1", UserName = "admin@demo.school", NormalizedUserName = "ADMIN@DEMO.SCHOOL", Email = "admin@demo.school", NormalizedEmail = "ADMIN@DEMO.SCHOOL", FirstName = "Test", LastName = "Admin" });

        _db.Grades.AddRange(_grade10, _grade11);
        _math = new Subject { Name = "Mathematics", Grade = _grade10 };
        _physics = new Subject { Name = "Physics", Grade = _grade11 };
        _db.Subjects.AddRange(_math, _physics);

        _student = new Student
        {
            FullName = "Test Student",
            Grade = _grade10.Name,
            EmailAddress = "test.student@demo.school",
            PhoneNo = "01000000000",
            DateOfBirth = new DateTime(2009, 1, 1),
            Gender = "Female"
        };
        _db.Students.Add(_student);

        _assignment = new Assignment
        {
            Title = "Algebra worksheet",
            Description = "Exercises 1 to 12",
            Grade = _grade10,
            Subject = _math,
            DueDate = DateTime.Today.AddDays(-2),
            TotalMarks = 20,
            CreatedAt = DateTime.Today.AddDays(-9),
            TeacherId = "teacher-1"
        };
        _db.Assignments.Add(_assignment);

        _submission = new StudentAssignment
        {
            Assignment = _assignment,
            StudentId = "user-1",
            IsSubmitted = false
        };
        _db.StudentAssignments.Add(_submission);

        try
        {
            _db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            var names = string.Join(", ", ex.Entries.Select(e => e.Entity.GetType().Name));
            throw new InvalidOperationException($"Seed failed on: {names}", ex);
        }

        _audit = new AuditService(_db);
        _rules = new SchoolRules(_db, _audit);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    // ---------- enrolment ----------

    [Fact]
    public async Task Enrolment_into_a_subject_of_another_grade_is_refused()
    {
        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.EnrollAsync(_student.Id, _physics.Id, "admin-1", "admin@demo.school"));

        Assert.Contains("own grade", error.Message);
        Assert.Empty(_db.Enrollments);
    }

    [Fact]
    public async Task Enrolment_into_a_matching_grade_is_recorded_and_audited()
    {
        await _rules.EnrollAsync(_student.Id, _math.Id, "admin-1", "admin@demo.school");
        await _db.SaveChangesAsync();

        var enrollment = Assert.Single(_db.Enrollments);
        Assert.Equal(_math.Id, enrollment.SubjectId);
        Assert.Equal("admin-1", enrollment.EnrolledBy);

        var entry = Assert.Single(_db.AuditEntries.Where(a => a.Action == "enrolment.added"));
        Assert.Equal("admin@demo.school", entry.ActorEmail);
        Assert.Contains("Mathematics", entry.Details);
    }

    [Fact]
    public async Task A_student_cannot_be_enrolled_twice_in_the_same_subject()
    {
        await _rules.EnrollAsync(_student.Id, _math.Id, "admin-1", "admin@demo.school");
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.EnrollAsync(_student.Id, _math.Id, "admin-1", "admin@demo.school"));

        Assert.Contains("already enrolled", error.Message);
    }

    // ---------- grading ----------

    [Fact]
    public async Task Grading_work_that_was_not_handed_in_is_refused()
    {
        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.GradeAsync(_submission.Id, 15, "teacher-1", "teacher@demo.school"));

        Assert.Contains("not been handed in", error.Message);
        Assert.False(_submission.IsGraded);
    }

    [Fact]
    public async Task Marks_above_the_assignment_total_are_refused()
    {
        _submission.IsSubmitted = true;
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.GradeAsync(_submission.Id, 21, "teacher-1", "teacher@demo.school"));

        Assert.Contains("between 0 and 20", error.Message);
        Assert.Null(_submission.ObtainedMarks);
    }

    [Fact]
    public async Task Grading_records_the_mark_and_the_audit_line_keeps_the_previous_one()
    {
        _submission.IsSubmitted = true;
        await _db.SaveChangesAsync();

        await _rules.GradeAsync(_submission.Id, 14, "teacher-1", "teacher@demo.school");
        await _db.SaveChangesAsync();
        Assert.Equal(14, _submission.ObtainedMarks);
        Assert.True(_submission.IsGraded);

        await _rules.GradeAsync(_submission.Id, 17, "teacher-1", "teacher@demo.school");
        await _db.SaveChangesAsync();

        var entries = _db.AuditEntries.Where(a => a.Action == "grade.recorded").OrderBy(a => a.At).ToList();
        Assert.Equal(2, entries.Count);
        Assert.Contains("changed from 14/20 to 17/20", entries[1].Details);
    }

    // ---------- who may mark ----------

    [Fact]
    public async Task A_teacher_cannot_mark_another_teachers_assignment()
    {
        _submission.IsSubmitted = true;
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.GradeAsync(_submission.Id, 18, "teacher-2", "other.teacher@demo.school"));

        Assert.Contains("another teacher's assignment", error.Message);
        Assert.Null(_submission.ObtainedMarks);
        Assert.False(_submission.IsGraded);
    }

    [Fact]
    public async Task An_admin_may_mark_any_teachers_assignment()
    {
        _submission.IsSubmitted = true;
        await _db.SaveChangesAsync();

        await _rules.GradeAsync(_submission.Id, 18, "admin-1", "admin@demo.school", isAdmin: true);
        await _db.SaveChangesAsync();

        Assert.Equal(18, _submission.ObtainedMarks);
        Assert.True(_submission.IsGraded);
    }

    [Fact]
    public async Task A_teacher_cannot_mark_another_teachers_quiz()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddDays(-1), DateTime.Now.AddHours(2));
        var submission = new StudentQuizSubmission
        {
            QuizId = quiz.Id,
            StudentId = "user-1",
            StudentName = "Test Student",
            SubmissionTime = DateTime.Now,
            IsSubmitted = true
        };
        _db.StudentQuizSubmissions.Add(submission);
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.GradeQuizAsync(submission.Id, 8, "teacher-2", "other.teacher@demo.school"));

        Assert.Contains("another teacher's quiz", error.Message);
        Assert.Null(submission.ObtainedMarks);
    }

    [Fact]
    public async Task The_teacher_who_set_the_quiz_can_mark_it()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddDays(-1), DateTime.Now.AddHours(2));
        var submission = new StudentQuizSubmission
        {
            QuizId = quiz.Id,
            StudentId = "user-1",
            StudentName = "Test Student",
            SubmissionTime = DateTime.Now,
            IsSubmitted = true
        };
        _db.StudentQuizSubmissions.Add(submission);
        await _db.SaveChangesAsync();

        await _rules.GradeQuizAsync(submission.Id, 8, "teacher-1", "teacher@demo.school");
        await _db.SaveChangesAsync();

        Assert.Equal(8, submission.ObtainedMarks);
        Assert.Contains(_db.AuditEntries, a => a.Action == "grade.recorded" && a.Details.Contains("8/10"));
    }

    // ---------- attendance ----------
    [Fact]
    public async Task Attendance_for_a_future_day_is_refused()
    {
        var error = await Assert.ThrowsAsync<DomainRuleException>(
            () => _rules.SaveAttendanceAsync(_student.Id, DateTime.Today.AddDays(1), true, "teacher-1", "t@demo.school"));

        Assert.Contains("has not happened yet", error.Message);
        Assert.Empty(_db.Attendances);
    }

    [Fact]
    public async Task A_second_save_for_the_same_day_corrects_the_first_record()
    {
        var today = DateTime.Today;
        await _rules.SaveAttendanceAsync(_student.Id, today, true, "teacher-1", "t@demo.school");
        await _db.SaveChangesAsync();

        await _rules.SaveAttendanceAsync(_student.Id, today, false, "teacher-1", "t@demo.school");
        await _db.SaveChangesAsync();

        var record = Assert.Single(_db.Attendances);
        Assert.False(record.IsPresent);
        Assert.Single(_db.AuditEntries.Where(a => a.Action == "attendance.recorded"));
        Assert.Single(_db.AuditEntries.Where(a => a.Action == "attendance.corrected"));
    }

    [Fact]
    public async Task Saving_the_same_value_twice_writes_no_second_audit_line()
    {
        var today = DateTime.Today;
        await _rules.SaveAttendanceAsync(_student.Id, today, true, "teacher-1", "t@demo.school");
        await _db.SaveChangesAsync();

        await _rules.SaveAttendanceAsync(_student.Id, today, true, "teacher-1", "t@demo.school");
        await _db.SaveChangesAsync();

        Assert.Single(_db.AuditEntries.Where(a => a.Action.StartsWith("attendance.")));
    }

    // ---------- quiz scoring ----------

    private Quiz MakeQuiz(bool withEssay, DateTime start, DateTime end, bool active = true)
    {
        var quiz = new Quiz
        {
            Name = withEssay ? "Quiz with essay" : "Quiz, multiple choice only",
            Grade = _grade10,
            Subject = _math,
            TotalMarks = 10,
            StartTime = start,
            EndTime = end,
            IsActive = active,
            TeacherId = "teacher-1",
            CreatedAt = DateTime.Today.AddDays(-2)
        };
        quiz.Questions.Add(new QuizQuestion
        {
            QuestionText = "2 + 2?",
            QuestionType = QuestionType.MultipleChoice,
            Option1 = "3", Option2 = "4", Option3 = "5", Option4 = "6",
            CorrectOption = 2
        });
        quiz.Questions.Add(new QuizQuestion
        {
            QuestionText = "3 x 3?",
            QuestionType = QuestionType.MultipleChoice,
            Option1 = "6", Option2 = "8", Option3 = "9", Option4 = "12",
            CorrectOption = 3
        });
        if (withEssay)
        {
            quiz.Questions.Add(new QuizQuestion
            {
                QuestionText = "Explain your method.",
                QuestionType = QuestionType.Essay
            });
        }
        _db.Quizzes.Add(quiz);
        try
        {
            _db.SaveChanges();
        }
        catch (DbUpdateException ex)
        {
            var names = string.Join(", ", ex.Entries.Select(e => e.Entity.GetType().Name));
            throw new InvalidOperationException($"Quiz seed failed on: {names}", ex);
        }
        return quiz;
    }

    [Fact]
    public async Task A_closed_quiz_cannot_be_submitted()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddDays(-5), DateTime.Now.AddDays(-3));

        var error = await Assert.ThrowsAsync<DomainRuleException>(() =>
            _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student",
                new Dictionary<int, int?>(), new Dictionary<int, string?>(), "user-1", "test.student@demo.school"));

        Assert.Contains("closes", error.Message);
    }

    [Fact]
    public async Task A_quiz_outside_its_window_cannot_be_submitted()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddDays(2), DateTime.Now.AddDays(3));

        var error = await Assert.ThrowsAsync<DomainRuleException>(() =>
            _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student",
                new Dictionary<int, int?>(), new Dictionary<int, string?>(), "user-1", "test.student@demo.school"));

        Assert.Contains("opens", error.Message);
    }

    [Fact]
    public async Task Multiple_choice_is_scored_and_a_quiz_without_essays_is_marked_complete()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddHours(-1), DateTime.Now.AddHours(1));
        var questions = quiz.Questions.OrderBy(q => q.Id).ToList();

        var submission = await _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student",
            new Dictionary<int, int?> { [questions[0].Id] = 2, [questions[1].Id] = 4 }, // one right, one wrong
            new Dictionary<int, string?>(), "user-1", "test.student@demo.school");
        await _db.SaveChangesAsync();

        Assert.True(submission.IsGraded);
        Assert.Equal(5, submission.ObtainedMarks); // one of two correct, out of 10
        Assert.Equal(2, submission.Answers.Count);
        Assert.Single(_db.AuditEntries.Where(a => a.Action == "quiz.submitted"));
    }

    [Fact]
    public async Task A_quiz_with_an_essay_waits_for_a_teacher()
    {
        var quiz = MakeQuiz(true, DateTime.Now.AddHours(-1), DateTime.Now.AddHours(1));
        var questions = quiz.Questions.OrderBy(q => q.Id).ToList();

        var submission = await _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student",
            new Dictionary<int, int?> { [questions[0].Id] = 2, [questions[1].Id] = 3 },
            new Dictionary<int, string?> { [questions[2].Id] = "I added the numbers." },
            "user-1", "test.student@demo.school");
        await _db.SaveChangesAsync();

        Assert.False(submission.IsGraded);
        Assert.Null(submission.ObtainedMarks);
        Assert.Equal("I added the numbers.", submission.Answers.Last().EssayAnswer);
    }

    [Fact]
    public async Task A_quiz_cannot_be_submitted_twice()
    {
        var quiz = MakeQuiz(false, DateTime.Now.AddHours(-1), DateTime.Now.AddHours(1));
        var questions = quiz.Questions.OrderBy(q => q.Id).ToList();
        var answers = new Dictionary<int, int?> { [questions[0].Id] = 2 };

        await _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student", answers,
            new Dictionary<int, string?>(), "user-1", "test.student@demo.school");
        await _db.SaveChangesAsync();

        var error = await Assert.ThrowsAsync<DomainRuleException>(() =>
            _rules.SubmitQuizAsync(quiz.Id, "user-1", "Test Student", answers,
                new Dictionary<int, string?>(), "user-1", "test.student@demo.school"));

        Assert.Contains("already submitted", error.Message);
    }
}
