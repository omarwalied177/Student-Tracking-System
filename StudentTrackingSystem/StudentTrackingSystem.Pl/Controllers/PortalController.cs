using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using StudentTrackingSystem.DAL.Data.Contexts;
using StudentTrackingSystem.Pl.Services;
using StudentTrackingSystem.Pl.ViewModels;

namespace StudentTrackingSystem.Pl.Controllers
{
    /// <summary>
    /// The public side of the portal: a read-only tour of the demo school, and a one-click way into
    /// the three role dashboards so a visitor does not have to type a demo password.
    /// </summary>
    [AllowAnonymous]
    public class PortalController : Controller
    {
        private readonly PortalData _portal;
        private readonly AppDbContext _db;
        private readonly SignInManager<AppUser> _signInManager;
        private readonly IConfiguration _config;

        public PortalController(PortalData portal, AppDbContext db, SignInManager<AppUser> signInManager, IConfiguration config)
        {
            _portal = portal;
            _db = db;
            _signInManager = signInManager;
            _config = config;
        }

        private bool DemoEnabled =>
            !string.Equals(_config["SeedDemo:Enabled"], "false", StringComparison.OrdinalIgnoreCase);

        private string DemoPassword => _config["SeedDemo:Password"] is { Length: > 0 } p ? p : "Demo@12345";

        public IActionResult School()
        {
            var model = new SchoolTourViewModel
            {
                Stats = _portal.GetStats(),
                Grades = _portal.GetGrades(),
                Subjects = _portal.GetSubjects(),
                Teachers = _portal.GetTeachers(),
                Assignments = _portal.GetAssignments(),
                Quizzes = _portal.GetQuizzes(),
                AttendanceDays = _portal.GetAttendanceDays(),
                GeneratedAt = DateTime.Now
            };
            return View(model);
        }

        /// <summary>
        /// Signs the visitor into one of the seeded demo accounts. Only available while the demo school
        /// is seeded; a deployment with SeedDemo:Enabled=false has no such shortcut.
        /// </summary>
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EnterDemo(string role)
        {
            if (!DemoEnabled)
            {
                TempData["Error"] = "The demo accounts are turned off on this deployment. Sign in with your own account.";
                return RedirectToAction("SignIn", "Account");
            }

            var normalised = (role ?? string.Empty).Trim().ToLowerInvariant();
            string? email = normalised switch
            {
                "admin" => _db.Users
                    .Where(u => _db.UserRoles.Any(r => r.UserId == u.Id && r.RoleId == DAL.Consts.Constants.AdminRoleId))
                    .Select(u => u.Email).FirstOrDefault(),
                "teacher" => _db.Teatchers.OrderBy(t => t.Id).Select(t => t.Email).FirstOrDefault(),
                "student" => _db.Students.OrderBy(s => s.Id).Select(s => s.EmailAddress).FirstOrDefault(),
                _ => null
            };

            if (string.IsNullOrWhiteSpace(email))
            {
                TempData["Error"] = "That demo account is not seeded in this database.";
                return RedirectToAction("SignIn", "Account");
            }

            var user = await _db.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user == null)
            {
                TempData["Error"] = "That demo account is not seeded in this database.";
                return RedirectToAction("SignIn", "Account");
            }

            var result = await _signInManager.PasswordSignInAsync(user, DemoPassword, isPersistent: false, lockoutOnFailure: false);
            if (!result.Succeeded)
            {
                TempData["Error"] = "This deployment does not use the demo password. Sign in with your own account.";
                return RedirectToAction("SignIn", "Account");
            }

            var roles = await _db.UserRoles.Where(r => r.UserId == user.Id).Select(r => r.RoleId).ToListAsync();
            if (roles.Contains(DAL.Consts.Constants.AdminRoleId))
                return RedirectToAction("AdminDashboard", "Dashboard");
            if (roles.Contains(DAL.Consts.Constants.TeatcherRoleId))
                return RedirectToAction("TeacherDashboard", "Dashboard");
            return RedirectToAction("StudentDashboard", "Dashboard");
        }
    }
}
