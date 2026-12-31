using System.ComponentModel.DataAnnotations;

namespace StudentTrackingSystem.DAL.Models
{
    /// <summary>
    /// One line in the audit trail. Every state change the school cares about writes one:
    /// who did it, what they did, to which record, and what the values were.
    /// </summary>
    public class AuditEntry
    {
        public int Id { get; set; }

        [Required]
        public DateTime At { get; set; } = DateTime.UtcNow;

        /// <summary>Identity user id of the actor. Null when the actor is the seeder or a system job.</summary>
        public string? ActorId { get; set; }

        [MaxLength(120)]
        public string ActorEmail { get; set; } = "system";

        /// <summary>Short verb, e.g. "grade.recorded", "attendance.saved", "enrolment.added".</summary>
        [Required]
        [MaxLength(60)]
        public string Action { get; set; } = string.Empty;

        [Required]
        [MaxLength(60)]
        public string EntityType { get; set; } = string.Empty;

        [MaxLength(60)]
        public string EntityId { get; set; } = string.Empty;

        /// <summary>What changed, in plain text. No secrets, no passwords.</summary>
        [MaxLength(500)]
        public string Details { get; set; } = string.Empty;
    }
}
