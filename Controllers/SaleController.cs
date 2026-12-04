using ClothingStore.Data;
using ClothingStore.Models.Sales;
using ClothingStore.Services;
using Microsoft.AspNetCore.Identity;
using ClothingStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    public class SaleController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPricingService _pricing;
        private readonly UserManager<ApplicationUser> _userManager;

        public SaleController(ApplicationDbContext context, IPricingService pricing, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _pricing = pricing;
            _userManager = userManager;
        }

        private async Task<List<SaleCampaign>> GetActiveCampaignsAsync()
        {
            var now = DateTime.UtcNow;
            return await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
                .ToListAsync();
        }

        // GET: /Sale
        public async Task<IActionResult> Index()
        {
            var campaigns = await GetActiveCampaignsAsync();

            if (!campaigns.Any())
            {
                ViewData["Products"] = new List<Product>();
                return View();
            }

            var allActiveProducts = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants).ThenInclude(v => v.SizeMaster)
                .Include(p => p.Variants).ThenInclude(v => v.ColorMaster)
                .Include(p => p.Images)
                .AsSplitQuery()
                .Where(p => p.IsActive)
                .ToListAsync();

            // Only keep products that actually resolve to a real discount (> 0%)
            var discountedProducts = allActiveProducts
                .Where(p => _pricing.GetPricing(p, campaigns).IsOnSale)
                .OrderByDescending(p => p.CreatedAt)
                .ToList();

            ViewData["Products"] = discountedProducts;
            ViewData["ActiveCampaigns"] = campaigns;

            var userId = _userManager.GetUserId(User);
            if (userId is not null)
            {
                ViewData["WishlistedProductIds"] = (await _context.Wishlists
                    .Where(w => w.UserId == userId)
                    .Select(w => w.ProductId)
                    .ToListAsync())
                    .ToHashSet();
            }
            else
            {
                ViewData["WishlistedProductIds"] = new HashSet<int>();
            }

            return View();
        }
    }
}