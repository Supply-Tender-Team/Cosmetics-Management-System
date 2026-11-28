using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TenderSystem.Infrastructure;

namespace TenderSystem.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Roles = Roles.Admin)]
public class AnalyticsController : Controller
{
    [HttpGet]
    public IActionResult Index() => RedirectToAction("Index", "Dashboard");
}
