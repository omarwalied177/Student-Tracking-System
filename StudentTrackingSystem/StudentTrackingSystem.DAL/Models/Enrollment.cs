using System.ComponentModel.DataAnnotations;

namespace StudentTrackingSystem.DAL.Models
{
    /// <summary>
    /// A student's place on a subject. The rule that matters: a student may only be enrolled in a subject
    /// that belongs to their own grade, and only once.
    /// </summary>
    public class Enrollment
    {
        public int Id { get; set; }

        public int StudentId { get; set; }
        public Student? Student { get; set; }

        public int SubjectId { get; set; }
        public Subject? Subject { get; set; }

        public DateTime EnrolledAt { get; set; } = DateTime.UtcNow;

        /// <summary>Identity user id of whoever enrolled them.</summary>
        public string? EnrolledBy { get; set; }
    }
}
