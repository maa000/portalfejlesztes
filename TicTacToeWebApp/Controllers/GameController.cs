using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace TicTacToeWebApp.Controllers
{
    [Authorize]
    public class GameController : Controller
    {
        public IActionResult Index()
        {
            return View();
        }
    }
}
