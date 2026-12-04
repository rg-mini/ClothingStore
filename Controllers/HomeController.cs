using System.Diagnostics;
using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Models.Dashboard;
using ClothingStore.Services;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public HomeController(ILogger<HomeController> logger, ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _logger = logger;
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var settings = await _context.DashboardSettings.FirstAsync();

            var vm = new CustomerDashboardViewModel
            {
                ActiveTemplate = settings.ActiveTemplate,
                ColorSpecialColor = settings.ColorSpecialColor,
                ColorSpecialText = ColorSpecialTextProvider.GetText(settings.ColorSpecialColor, settings.ColorSpecialText),
                ColorSpecialIsDark = ColorSpecialTextProvider.IsDarkBackground(settings.ColorSpecialColor),
                ShowNewArrivals = settings.ShowNewArrivals,

                Banners = await _context.Banners
                    .Where(b => b.IsActive)
                    .OrderBy(b => b.DisplayOrder)
                    .ToListAsync(),

                GenderSections = await _context.GenderSections
                    .Include(g => g.Category)
                    .Where(g => g.IsActive)
                    .OrderBy(g => g.DisplayOrder)
                    .ToListAsync(),

                CategoryShowcaseItems = await _context.CategoryShowcaseItems
                    .Include(c => c.Category)
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync()
            };

            vm.ColorSpecialProducts = await _context.Products
                .Where(p => p.IsActive && p.Variants.Any(v => v.Color == settings.ColorSpecialColor))
                .Include(p => p.Category)
                .OrderByDescending(p => p.CreatedAt)
                .Take(5)
                .ToListAsync();
            vm.FeaturedProducts = await _context.Products
                .Where(p => p.IsActive && p.IsFeatured)
                .Include(p => p.Category)
                .OrderByDescending(p => p.CreatedAt)
                .Take(8)
                .ToListAsync();
            if (settings.ShowNewArrivals)
            {
                vm.NewArrivals = await _context.Products
                    .Where(p => p.IsActive)
                    .Include(p => p.Category)
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(8)
                    .ToListAsync();
            }

            vm.ShowBestSellers = settings.ShowBestSellers;
            if (settings.ShowBestSellers)
            {
                vm.BestSellers = await _context.OrderItems
                    .Where(oi => oi.Order!.Status != OrderStatus.Cancelled)
                    .GroupBy(oi => oi.ProductId)
                    .Select(g => new { ProductId = g.Key, TotalSold = g.Sum(oi => oi.Quantity) })
                    .OrderByDescending(x => x.TotalSold)
                    .Take(8)
                    .Join(_context.Products.Where(p => p.IsActive).Include(p => p.Category),
                          x => x.ProductId, p => p.Id, (x, p) => p)
                    .ToListAsync();
            }

            vm.ShowRecommendations = settings.ShowRecommendations;
            if (settings.ShowRecommendations)
            {
                var userId = _userManager.GetUserId(User);
                List<int> preferredCategoryIds = new();

                if (userId is not null)
                {
                    preferredCategoryIds = await _context.Wishlists
                        .Where(w => w.UserId == userId)
                        .Select(w => w.Product!.CategoryId)
                        .Distinct()
                        .ToListAsync();
                }

                var recommendationsQuery = _context.Products
                    .Include(p => p.Category)
                    .Where(p => p.IsActive);

                if (preferredCategoryIds.Any())
                {
                    recommendationsQuery = recommendationsQuery.Where(p => preferredCategoryIds.Contains(p.CategoryId));
                }

                vm.Recommendations = await recommendationsQuery
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(8)
                    .ToListAsync();

                if (vm.Recommendations.Count < 4)
                {
                    var excludeIds = vm.Recommendations.Select(p => p.Id).ToList();
                    var filler = await _context.Products
                        .Include(p => p.Category)
                        .Where(p => p.IsActive && !excludeIds.Contains(p.Id))
                        .OrderByDescending(p => p.CreatedAt)
                        .Take(8 - vm.Recommendations.Count)
                        .ToListAsync();
                    vm.Recommendations.AddRange(filler);
                }
            }

            vm.ShowPromotion = settings.ShowPromotion;
            if (settings.ShowPromotion)
            {
                vm.PromotionImageUrl = settings.PromotionImageUrl;
                vm.PromotionTitle = settings.PromotionTitle;
                vm.PromotionText = settings.PromotionText;
                vm.PromotionButtonText = settings.PromotionButtonText;
                vm.PromotionLinkUrl = settings.PromotionLinkUrl;
            }

            var shownIds = vm.FeaturedProducts
                .Concat(vm.NewArrivals).Concat(vm.BestSellers).Concat(vm.Recommendations).Concat(vm.ColorSpecialProducts)
                .Select(p => p.Id).Distinct().ToList();

            var availableIds = await _context.Products
                .Where(p => shownIds.Contains(p.Id))
                .Where(ProductAvailability.IsAvailableExpr)
                .Select(p => p.Id)
                .ToListAsync();

            vm.UnavailableProductIds = shownIds.Except(availableIds).ToHashSet();

            string viewName = settings.ActiveTemplate switch
            {
                DashboardTemplate.Minimalist => "Index_Minimalist",
                DashboardTemplate.Playful => "Index_Playful",
                _ => "Index_Elegant"
            };

            return View(viewName, vm);
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}