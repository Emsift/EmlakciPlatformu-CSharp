using Microsoft.AspNetCore.Mvc;

namespace EmlakciPlatformu.Controllers;

public class HomeController : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View();
}
