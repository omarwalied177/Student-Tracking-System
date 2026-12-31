using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.BLL.Domain;
using StudentTrackingSystem.DAL.Data.Contexts;

namespace StudentTrackingSystem.Pl.Controllers
{
    /// <summary>
    /// The audit trail, readable. Every rule in SchoolRules writes one of these lines; this screen is
    /// where an administrator can see who changed what, and when.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class AuditController : Controller
    {
        private readonly AuditService _audit;
        private readonly AppDbContext _db;

        public AuditController(AuditService audit, AppDbContext db)
        {
            _audit = audit;
            _db = db;
        }

        public async Task<IActionResult> Index(string? kind = null, string? entity = null)
        {
            var query = _db.AuditEntries.AsQueryable();

            if (!string.IsNullOrWhiteSpace(kind))
                query = query.Where(a => a.Action == kind);
            if (!string.IsNullOrWhiteSpace(entity))
                query = query.Where(a => a.EntityType == entity);

            ViewBag.Actions = await _db.AuditEntries.Select(a => a.Action).Distinct().OrderBy(a => a).ToListAsync();
            ViewBag.Entities = await _db.AuditEntries.Select(a => a.EntityType).Distinct().OrderBy(a => a).ToListAsync();
            ViewBag.SelectedAction = kind;
            ViewBag.SelectedEntity = entity;

            var entries = await query.OrderByDescending(a => a.At).Take(200).ToListAsync();
            return View(entries);
        }
    }
}
