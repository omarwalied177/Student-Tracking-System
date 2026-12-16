using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace StudentTrackingSystem.Pl.Controllers
{
    [Authorize(Roles = "Admin")]
    public class RoleController1 : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
