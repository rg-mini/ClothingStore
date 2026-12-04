using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    // Deliberately NOT [Authorize] at the class level — guests must still
    // get a valid (zero) response instead of being redirected to login.
    public class NavbarController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public NavbarController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Navbar/GetCounts
        [HttpGet]
        public async Task<IActionResult> GetCounts()
        {
            if (User.Identity?.IsAuthenticated != true)
            {
                return Json(new { cartCount = 0, wishlistCount = 0 });
            }

            var userId = _userManager.GetUserId(User);

            int cartCount = await _context.CartItems
                .Where(c => c.UserId == userId)
                .SumAsync(c => (int?)c.Quantity) ?? 0;

            int wishlistCount = await _context.Wishlists
                .CountAsync(w => w.UserId == userId);

            return Json(new { cartCount, wishlistCount });
        }
    }
}