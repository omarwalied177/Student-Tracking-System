using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.BLL.Domain;
using StudentTrackingSystem.DAL.Data.Contexts;

namespace StudentTrackingSystem.Pl.Controllers
{
    /// <summary>
    /// Admin screen for enrolment: which students sit which subjects. The rule that a student may only be
    /// enrolled in a subject of their own grade lives in SchoolRules, not here.
    /// </summary>
    [Authorize(Roles = "Admin")]
    public class EnrollmentsController : Controller
    {
        private readonly AppDbContext _db;
        private readonly SchoolRules _rules;

        public EnrollmentsController(AppDbContext db, SchoolRules rules)
        {
            _db = db;
            _rules = rules;
        }

        public async Task<IActionResult> Index(string? grade = null)
        {
            var query = _db.Enrollments
                .Include(e => e.Student)
                .Include(e => e.Subject).ThenInclude(s => s!.Grade)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(grade))
                query = query.Where(e => e.Student!.Grade == grade);

            ViewBag.Grades = await _db.Grades.OrderBy(g => g.Name).Select(g => g.Name).ToListAsync();
            ViewBag.SelectedGrade = grade;
            ViewBag.Students = await _db.Students.OrderBy(s => s.FullName)
                .Select(s => new SelectListItem($"{s.FullName} ({s.Grade})", s.Id.ToString())).ToListAsync();
            ViewBag.Subjects = await _db.Subjects.Include(s => s.Grade).OrderBy(s => s.Name)
                .Select(s => new SelectListItem($"{s.Name} ({s.Grade!.Name})", s.Id.ToString())).ToListAsync();

            var rows = await query
                .OrderBy(e => e.Student!.Grade).ThenBy(e => e.Student!.FullName).ThenBy(e => e.Subject!.Name)
                .ToListAsync();

            return View(rows);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(int studentId, int subjectId, string? grade)
        {
            try
            {
                await _rules.EnrollAsync(studentId, subjectId, User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, User.Identity?.Name);
                await _db.SaveChangesAsync();
                TempData["SuccessMessage"] = "Student enrolled.";
            }
            catch (DomainRuleException rule)
            {
                TempData["Error"] = rule.Message;
            }

            return RedirectToAction(nameof(Index), new { grade });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, string? grade)
        {
            try
            {
                await _rules.RemoveEnrollmentAsync(id, User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, User.Identity?.Name);
                await _db.SaveChangesAsync();
                TempData["SuccessMessage"] = "Enrolment removed.";
            }
            catch (DomainRuleException rule)
            {
                TempData["Error"] = rule.Message;
            }

            return RedirectToAction(nameof(Index), new { grade });
        }
    }
}
