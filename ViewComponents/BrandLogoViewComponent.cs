using ClothingStore.Data;
using ClothingStore.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.ViewComponents
{
    // Returns the current brand logo (or null if none is uploaded). A tiny read-only query,
    // done at most once per request however many places show the logo.
    public class BrandLogoViewComponent : ViewComponent
    {
        private const string CacheKey = "BrandLogoUrl";
        private readonly ApplicationDbContext _context;

        public BrandLogoViewComponent(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IViewComponentResult> InvokeAsync(string mode)
        {
            var info = new BrandInfo(await GetLogoUrlAsync());

            string view = mode switch
            {
                "loader" => "Loader",   // full-screen loader
                "mini" => "Mini",       // small mark inside product placeholders
                _ => "Navbar"
            };

            return View(view, info);
        }

        private async Task<string?> GetLogoUrlAsync()
        {
            if (HttpContext.Items.TryGetValue(CacheKey, out var cached))
                return cached as string;

            var url = await _context.DashboardSettings
                .AsNoTracking()
                .Select(s => s.LogoUrl)
                .FirstOrDefaultAsync();

            HttpContext.Items[CacheKey] = url;
            return url;
        }
    }
}