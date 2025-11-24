using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using System.Threading.Tasks;
using TicTacToeWebApp.Data;
using TicTacToeWebApp.Models;
using TicTacToeWebApp.Services;
using Microsoft.EntityFrameworkCore;

namespace TicTacToeWebApp.Controllers
{
    public class AccountController : Controller
    {
        private readonly TicTacToeDbContext _db;

        public AccountController(TicTacToeDbContext db)
        {
            _db = db;
        }

        // GET: /Account/Register
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        // POST: /Account/Register
        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            if (model.Password != model.ConfirmPassword)
            {
                ModelState.AddModelError("", "A két jelszó nem egyezik.");
                return View(model);
            }

            var exists = await _db.UserAccounts
                .AnyAsync(u => u.UserName == model.UserName || u.Email == model.Email);

            if (exists)
            {
                ModelState.AddModelError("", "Ilyen felhasználónév vagy email már létezik.");
                return View(model);
            }

            var user = new UserAccount
            {
                UserName = model.UserName,
                Email = model.Email,
                PasswordHash = PasswordHasher.Hash(model.Password)
            };

            _db.UserAccounts.Add(user);
            await _db.SaveChangesAsync();

            // Azonnali beléptetés regisztráció után
            await SignInAsync(user, false);

            return RedirectToAction("Index", "Home");
        }

        // GET: /Account/Login
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View();
        }

        // POST: /Account/Login
        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _db.UserAccounts
                .FirstOrDefaultAsync(u =>
                    u.UserName == model.UserNameOrEmail ||
                    u.Email == model.UserNameOrEmail);

            if (user == null || !PasswordHasher.Verify(model.Password, user.PasswordHash))
            {
                ModelState.AddModelError("", "Hibás felhasználónév/email vagy jelszó.");
                return View(model);
            }

            await SignInAsync(user, model.RememberMe);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }

        // POST: /Account/Logout
        [HttpPost]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Index", "Home");
        }

        private async Task SignInAsync(UserAccount user, bool isPersistent)
        {
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(ClaimTypes.Email, user.Email)
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties { IsPersistent = isPersistent });
        }
    }
}

