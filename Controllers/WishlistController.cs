using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Models.Sales;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    [Authorize] // must be logged in to use wishlist
    public class WishlistController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public WishlistController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: /Wishlist  (the user's saved products, shown with the shared product cards)
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var items = await _context.Wishlists
                .Where(w => w.UserId == userId)
                .Include(w => w.Product).ThenInclude(p => p!.Category)
                .Include(w => w.Product).ThenInclude(p => p!.Variants).ThenInclude(v => v.SizeMaster)
                .Include(w => w.Product).ThenInclude(p => p!.Variants).ThenInclude(v => v.ColorMaster)
                .Include(w => w.Product).ThenInclude(p => p!.Images)
                .AsSplitQuery()
                .OrderByDescending(w => w.CreatedAt).ThenByDescending(w => w.Id)
                .ToListAsync();

            var products = items.Where(w => w.Product != null).Select(w => w.Product!).ToList();

            // The heart state comes from this user's wishlist rows, not from "everything on this page".
            ViewData["WishlistedProductIds"] = items.Select(w => w.ProductId).ToHashSet();
            ViewData["ActiveCampaigns"] = await GetActiveCampaignsAsync();

            return View(products);
        }

        // POST: /Wishlist/Toggle
        // AJAX endpoint: adds if not present, removes if already present, and returns the resulting state.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Toggle(int productId)
        {
            var userId = _userManager.GetUserId(User);

            var existing = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);

            if (existing is not null)
            {
                _context.Wishlists.Remove(existing);
                await _context.SaveChangesAsync();
                return Json(new { wishlisted = false });
            }

            _context.Wishlists.Add(new Wishlist { UserId = userId!, ProductId = productId });
            await _context.SaveChangesAsync();
            return Json(new { wishlisted = true });
        }

        private async Task<List<SaleCampaign>> GetActiveCampaignsAsync()
        {
            var now = DateTime.UtcNow;
            return await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
                .ToListAsync();
        }
    }
}