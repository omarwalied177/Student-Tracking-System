using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentTrackingSystem.Pl.Services;

namespace StudentTrackingSystem.PL.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly PortalData _portal;

        public DashboardController(PortalData portal) => _portal = portal;

        private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;

        [Authorize(Roles = "Teatcher")]
        public IActionResult TeacherDashboard()
        {
            var model = _portal.BuildTeacherDashboard(CurrentUserId);
            if (model == null)
                return RedirectToAction("Index", "Profile");

            ViewData["Title"] = "Teacher Dashboard";
            return View(model);
        }

        [Authorize(Roles = "Student")]
        public IActionResult StudentDashboard()
        {
            var model = _portal.BuildStudentDashboard(CurrentUserId);
            if (model == null)
                return RedirectToAction("Index", "Profile");

            ViewData["Title"] = "Student Dashboard";
            return View(model);
        }

        [Authorize(Roles = "Admin")]
        public IActionResult AdminDashboard()
        {
            var model = _portal.BuildAdminDashboard(CurrentUserId);
            ViewData["Title"] = "Admin Dashboard";
            return View(model);
        }
    }
}
