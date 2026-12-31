using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.DAL.Models;
using Microsoft.EntityFrameworkCore;

namespace StudentTrackingSystem.BLL.Domain
{
    /// <summary>
    /// Writes the audit trail. Nothing here saves by itself: the caller saves once, so the change
    /// and its audit line land together or not at all.
    /// </summary>
    public class AuditService
    {
        private readonly AppDbContext _db;

        public AuditService(AppDbContext db) => _db = db;

        public void Record(string action, string entityType, object? entityId, string details, string? actorId, string? actorEmail)
        {
            _db.AuditEntries.Add(new AuditEntry
            {
                At = DateTime.UtcNow,
                Action = action,
                EntityType = entityType,
                EntityId = entityId?.ToString() ?? string.Empty,
                Details = Trim(details, 500),
                ActorId = actorId,
                ActorEmail = string.IsNullOrWhiteSpace(actorEmail) ? "system" : Trim(actorEmail!, 120)
            });
        }

        public Task<List<AuditEntry>> RecentAsync(int take = 50) =>
            _db.AuditEntries.OrderByDescending(a => a.At).Take(take).ToListAsync();

        public Task<List<AuditEntry>> ForEntityAsync(string entityType, string entityId, int take = 50) =>
            _db.AuditEntries
              .Where(a => a.EntityType == entityType && a.EntityId == entityId)
              .OrderByDescending(a => a.At)
              .Take(take)
              .ToListAsync();

        private static string Trim(string value, int max) =>
            value.Length <= max ? value : value.Substring(0, max - 1) + "…";
    }
}
