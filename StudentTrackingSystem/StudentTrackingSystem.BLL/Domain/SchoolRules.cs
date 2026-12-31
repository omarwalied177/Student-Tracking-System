using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Data.Models;
using StudentTrackingSystem.DAL.Models;

namespace StudentTrackingSystem.BLL.Domain
{
    /// <summary>
    /// The school's rules, in one place, so a controller cannot quietly break one.
    /// Each method either does the thing and writes an audit line, or throws DomainRuleException
    /// with a message a person can act on. The caller saves.
    /// </summary>
    public class SchoolRules
    {
        private readonly AppDbContext _db;
        private readonly AuditService _audit;

        public SchoolRules(AppDbContext db, AuditService audit)
        {
            _db = db;
            _audit = audit;
        }

        // ---------- enrolment ----------

        /// <summary>A student may only sit subjects of their own grade, and only once.</summary>
        public async Task<Enrollment> EnrollAsync(int studentId, int subjectId, string? actorId, string? actorEmail)
        {
            var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId)
                ?? throw new DomainRuleException("That student does not exist.");

            var subject = await _db.Subjects.Include(s => s.Grade).FirstOrDefaultAsync(s => s.Id == subjectId)
                ?? throw new DomainRuleException("That subject does not exist.");

            var subjectGrade = subject.Grade?.Name;
            if (!string.Equals(student.Grade, subjectGrade, StringComparison.OrdinalIgnoreCase))
            {
                throw new DomainRuleException(
                    $"{student.FullName} is in {student.Grade}; {subject.Name} is taught in {subjectGrade ?? "no grade"}. " +
                    "A student can only be enrolled in subjects of their own grade.");
            }

            var exists = await _db.Enrollments.AnyAsync(e => e.StudentId == studentId && e.SubjectId == subjectId);
            if (exists)
                throw new DomainRuleException($"{student.FullName} is already enrolled in {subject.Name}.");

            var enrollment = new Enrollment
            {
                StudentId = studentId,
                SubjectId = subjectId,
                EnrolledAt = DateTime.UtcNow,
                EnrolledBy = actorId
            };
            _db.Enrollments.Add(enrollment);

            _audit.Record("enrolment.added", "Enrollment", $"{studentId}:{subjectId}",
                $"{student.FullName} enrolled in {subject.Name} ({subjectGrade}).", actorId, actorEmail);

            return enrollment;
        }

        public async Task RemoveEnrollmentAsync(int enrollmentId, string? actorId, string? actorEmail)
        {
            var enrollment = await _db.Enrollments
                .Include(e => e.Student).Include(e => e.Subject)
                .FirstOrDefaultAsync(e => e.Id == enrollmentId)
                ?? throw new DomainRuleException("That enrolment does not exist.");

            _db.Enrollments.Remove(enrollment);
            _audit.Record("enrolment.removed", "Enrollment", enrollmentId,
                $"{enrollment.Student?.FullName} removed from {enrollment.Subject?.Name}.", actorId, actorEmail);
        }

        // ---------- submissions ----------

        /// <summary>
        /// Records a hand-in. The student must be in the grade the assignment was set for, and work that has
        /// already been marked is not silently overwritten - the teacher has to reopen it.
        /// </summary>
        public async Task<StudentAssignment> SubmitAssignmentAsync(
            int assignmentId, string studentUserId, string? fileUrl, string? actorId, string? actorEmail)
        {
            var assignment = await _db.Assignments.Include(a => a.Grade).FirstOrDefaultAsync(a => a.Id == assignmentId)
                ?? throw new DomainRuleException("That assignment does not exist.");

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == studentUserId)
                ?? throw new DomainRuleException("That student account does not exist.");

            var student = await _db.Students.FirstOrDefaultAsync(s => s.EmailAddress == user.Email)
                ?? throw new DomainRuleException("That account is not linked to a student record.");

            if (!string.Equals(student.Grade, assignment.Grade?.Name, StringComparison.OrdinalIgnoreCase))
                throw new DomainRuleException($"{assignment.Title} was set for {assignment.Grade?.Name}, not {student.Grade}.");

            var submission = await _db.StudentAssignments
                .FirstOrDefaultAsync(s => s.AssignmentId == assignmentId && s.StudentId == studentUserId);

            if (submission is { IsGraded: true })
                throw new DomainRuleException("That work has already been marked. Ask the teacher to reopen it before handing in again.");

            var isResubmission = submission is { IsSubmitted: true };
            if (submission == null)
            {
                submission = new StudentAssignment { AssignmentId = assignmentId, StudentId = studentUserId };
                _db.StudentAssignments.Add(submission);
            }

            submission.IsSubmitted = true;
            submission.SubmissionDate = DateTime.Now;
            if (!string.IsNullOrWhiteSpace(fileUrl))
                submission.SubmittedFileUrl = fileUrl;

            _audit.Record(isResubmission ? "submission.replaced" : "submission.received", "StudentAssignment",
                $"{studentUserId}:{assignmentId}",
                $"{student.FullName} {(isResubmission ? "handed in again" : "handed in")} {assignment.Title}.",
                actorId, actorEmail);

            return submission;
        }

        // ---------- grading ----------

        /// <summary>Marks sit between zero and the assignment total, and only handed-in work can be marked.</summary>
        public async Task GradeAsync(int studentAssignmentId, int marks, string? actorId, string? actorEmail, bool isAdmin = false)
        {
            var submission = await _db.StudentAssignments
                .Include(s => s.Assignment)
                .FirstOrDefaultAsync(s => s.Id == studentAssignmentId)
                ?? throw new DomainRuleException("That submission does not exist.");

            // A teacher marks work on their own assignments. Without this, any teacher could post any
            // submission id and change another teacher's marks.
            if (!isAdmin && !string.Equals(submission.Assignment?.TeacherId, actorId, StringComparison.Ordinal))
                throw new DomainRuleException("That submission belongs to another teacher's assignment.");

            if (!submission.IsSubmitted)
                throw new DomainRuleException("That work has not been handed in, so there is nothing to mark.");

            var total = submission.Assignment?.TotalMarks ?? 0;
            if (marks < 0 || marks > total)
                throw new DomainRuleException($"Marks must be between 0 and {total} for this assignment; {marks} is outside that range.");

            var previous = submission.ObtainedMarks;
            submission.ObtainedMarks = marks;
            submission.IsGraded = true;

            _audit.Record("grade.recorded", "StudentAssignment", studentAssignmentId,
                previous == null
                    ? $"{marks}/{total} for {submission.Assignment?.Title}."
                    : $"changed from {previous}/{total} to {marks}/{total} for {submission.Assignment?.Title}.",
                actorId, actorEmail);
        }

        /// <summary>A teacher marks the quizzes they set; marks stay inside the quiz total.</summary>
        public async Task<StudentQuizSubmission> GradeQuizAsync(int submissionId, int marks, string? actorId, string? actorEmail, bool isAdmin = false)
        {
            var submission = await _db.StudentQuizSubmissions
                .Include(s => s.Quiz)
                .FirstOrDefaultAsync(s => s.Id == submissionId)
                ?? throw new DomainRuleException("That submission does not exist.");

            if (!isAdmin && !string.Equals(submission.Quiz?.TeacherId, actorId, StringComparison.Ordinal))
                throw new DomainRuleException("That submission belongs to another teacher's quiz.");

            if (!submission.IsSubmitted)
                throw new DomainRuleException("That quiz has not been handed in, so there is nothing to mark.");

            var total = submission.Quiz?.TotalMarks ?? 0;
            if (marks < 0 || marks > total)
                throw new DomainRuleException($"Marks must be between 0 and {total} for this quiz; {marks} is outside that range.");

            var previous = submission.ObtainedMarks;
            submission.ObtainedMarks = marks;
            submission.IsGraded = true;

            _audit.Record("grade.recorded", "StudentQuizSubmission", submissionId,
                previous == null
                    ? $"{marks}/{total} for {submission.Quiz?.Name}."
                    : $"changed from {previous}/{total} to {marks}/{total} for {submission.Quiz?.Name}.",
                actorId, actorEmail);

            return submission;
        }

        // ---------- attendance ----------
        /// <summary>
        /// One record per student per day. A second save for the same day corrects the first rather than
        /// duplicating it, and both the first record and the correction stay in the audit trail.
        /// </summary>
        public async Task SaveAttendanceAsync(int studentId, DateTime date, bool isPresent, string? actorId, string? actorEmail)
        {
            var day = date.Date;
            if (day > DateTime.Today)
                throw new DomainRuleException("Attendance cannot be recorded for a day that has not happened yet.");

            var student = await _db.Students.FirstOrDefaultAsync(s => s.Id == studentId)
                ?? throw new DomainRuleException("That student does not exist.");

            var existing = await _db.Attendances.FirstOrDefaultAsync(a => a.StudentId == studentId && a.Date == day);
            if (existing == null)
            {
                _db.Attendances.Add(new Attendance { StudentId = studentId, Date = day, IsPresent = isPresent });
                _audit.Record("attendance.recorded", "Attendance", $"{studentId}:{day:yyyy-MM-dd}",
                    $"{student.FullName} marked {(isPresent ? "present" : "absent")} on {day:yyyy-MM-dd}.", actorId, actorEmail);
                return;
            }

            if (existing.IsPresent == isPresent)
                return; // nothing changed, nothing to audit

            existing.IsPresent = isPresent;
            _audit.Record("attendance.corrected", "Attendance", existing.Id,
                $"{student.FullName} on {day:yyyy-MM-dd} changed to {(isPresent ? "present" : "absent")}.", actorId, actorEmail);
        }

        // ---------- quiz scoring ----------

        /// <summary>
        /// Scores a quiz submission. Multiple choice is marked here against the stored correct option;
        /// essay answers wait for a teacher, so a quiz containing essays is not marked complete.
        /// The window is enforced here, not only in the browser.
        /// </summary>
        public async Task<StudentQuizSubmission> SubmitQuizAsync(
            int quizId,
            string studentUserId,
            string studentName,
            IReadOnlyDictionary<int, int?> selectedOptions,
            IReadOnlyDictionary<int, string?> essayAnswers,
            string? actorId,
            string? actorEmail)
        {
            var quiz = await _db.Quizzes.Include(q => q.Questions).FirstOrDefaultAsync(q => q.Id == quizId)
                ?? throw new DomainRuleException("That quiz does not exist.");

            if (!quiz.IsActive)
                throw new DomainRuleException("That quiz is closed.");

            var now = DateTime.Now;
            if (now < quiz.StartTime || now > quiz.EndTime)
                throw new DomainRuleException($"That quiz opens {quiz.StartTime:g} and closes {quiz.EndTime:g}.");

            var already = await _db.StudentQuizSubmissions
                .AnyAsync(s => s.QuizId == quizId && s.StudentId == studentUserId);
            if (already)
                throw new DomainRuleException("You have already submitted this quiz.");

            var questions = quiz.Questions.ToList();
            if (questions.Count == 0)
                throw new DomainRuleException("That quiz has no questions yet.");

            var multipleChoice = questions.Where(q => q.QuestionType == QuestionType.MultipleChoice).ToList();
            var correct = multipleChoice.Count(q =>
                selectedOptions.TryGetValue(q.Id, out var chosen) && chosen.HasValue && chosen.Value == q.CorrectOption);

            var submission = new StudentQuizSubmission
            {
                QuizId = quizId,
                StudentId = studentUserId,
                StudentName = studentName,
                SubmissionTime = now,
                IsSubmitted = true
            };

            foreach (var question in questions)
            {
                submission.Answers.Add(new StudentQuizAnswer
                {
                    QuestionId = question.Id,
                    SelectedOption = selectedOptions.TryGetValue(question.Id, out var choice) ? choice : null,
                    EssayAnswer = essayAnswers.TryGetValue(question.Id, out var essay) ? essay : null
                });
            }

            // Multiple choice carries its share of the total; the essay part stays open for a teacher.
            var mcShare = multipleChoice.Count == 0
                ? 0
                : (int)Math.Round(quiz.TotalMarks * (double)correct / questions.Count);

            var hasEssays = questions.Any(q => q.QuestionType == QuestionType.Essay);
            submission.ObtainedMarks = hasEssays ? null : mcShare;
            submission.IsGraded = !hasEssays;

            _db.StudentQuizSubmissions.Add(submission);
            _audit.Record("quiz.submitted", "Quiz", quizId,
                $"{studentName} submitted {quiz.Name}: {correct} of {multipleChoice.Count} multiple choice correct" +
                (hasEssays ? ", essay answers waiting for a teacher." : $", scored {mcShare}/{quiz.TotalMarks}."),
                actorId, actorEmail);

            return submission;
        }
    }
}
