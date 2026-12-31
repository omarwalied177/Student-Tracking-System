using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using StudentTrackingSystem.Models;
using StudentTrackingSystem.Pl.Services;
using StudentTrackingSystem.Pl.ViewModels;

namespace StudentTrackingSystem.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly PortalData _portal;
        private readonly IConfiguration _config;

        public HomeController(ILogger<HomeController> logger, PortalData portal, IConfiguration config)
        {
            _logger = logger;
            _portal = portal;
            _config = config;
        }

        /// <summary>
        /// The public front page. It needs no account: it describes the portal and shows live figures
        /// from the school database, so a visitor can see what the system does before signing in.
        /// </summary>
        [AllowAnonymous]
        public IActionResult Index()
        {
            var assignments = _portal.GetAssignments();
            var model = new LandingViewModel
            {
                Stats = _portal.GetStats(),
                DemoEnabled = !string.Equals(_config["SeedDemo:Enabled"], "false", StringComparison.OrdinalIgnoreCase),
                Upcoming = assignments.Where(a => a.IsOpen).OrderBy(a => a.DueDate).Take(3).ToList(),
                Subjects = _portal.GetSubjects().Take(4).ToList()
            };
            return View(model);
        }

        [AllowAnonymous]
        public IActionResult Privacy()
        {
            return View();
        }

        [AllowAnonymous]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            // The view binds StudentTrackingSystem.Pl.Models.ErrorViewModel (see Views/_ViewImports.cshtml);
            // the DAL carries an older copy under a different namespace and passing that one made the
            // error page itself throw, which is how a production 500 ended up printing a stack trace.
            return View(new StudentTrackingSystem.Pl.Models.ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
