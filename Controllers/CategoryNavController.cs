using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    public class CategoryNavController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CategoryNavController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: /CategoryNav/GetDepartments            -> Men, Women, Kids, Unisex
        // GET: /CategoryNav/GetDepartments?group=Kids -> Boys, Girls
        // Departments are virtual (they filter by TargetAudience). Empty ones are hidden.
        [HttpGet]
        public async Task<IActionResult> GetDepartments(string? group)
        {
            var present = (await _context.Products
                .Where(p => p.IsActive)
                .Select(p => p.TargetAudience)
                .Distinct()
                .ToListAsync()).ToHashSet();

            var items = new List<object>();

            if (string.Equals(group, "Kids", StringComparison.OrdinalIgnoreCase))
            {
                if (present.Contains(TargetAudience.Boys)) items.Add(new { key = "Boys", name = "Boys", type = "audience" });
                if (present.Contains(TargetAudience.Girls)) items.Add(new { key = "Girls", name = "Girls", type = "audience" });
            }
            else
            {
                if (present.Contains(TargetAudience.Men)) items.Add(new { key = "Men", name = "Men", type = "audience" });
                if (present.Contains(TargetAudience.Women)) items.Add(new { key = "Women", name = "Women", type = "audience" });
                if (present.Contains(TargetAudience.Boys) || present.Contains(TargetAudience.Girls))
                    items.Add(new { key = "Kids", name = "Kids", type = "group" });
                if (present.Contains(TargetAudience.Unisex)) items.Add(new { key = "Unisex", name = "Unisex", type = "audience" });
            }

            return Json(items);
        }

        // GET: /CategoryNav/GetCategories?audience=Men               -> top-level categories with Men products
        // GET: /CategoryNav/GetCategories?audience=Men&parentId=5    -> children of category 5
        [HttpGet]
        public async Task<IActionResult> GetCategories(string? audience, int? parentId)
        {
            var audiences = AudienceFilter.Parse(audience);
            var relevant = await GetRelevantCategoryIdsAsync(audiences);

            var all = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.Name, c.ParentCategoryId })
                .ToListAsync();

            var result = all
                .Where(c => c.ParentCategoryId == parentId && relevant.Contains(c.Id))
                .OrderBy(c => c.Name)
                .Select(c => new
                {
                    id = c.Id,
                    name = c.Name,
                    hasChildren = all.Any(x => x.ParentCategoryId == c.Id && relevant.Contains(x.Id))
                })
                .ToList();

            return Json(result);
        }
        //-----------------------------------
        // GET: /CategoryNav/GetFabrics
        [HttpGet]
        public async Task<IActionResult> GetFabrics()
        {
            var items = await _context.FabricMasters
                .AsNoTracking()
                .Where(f => f.IsActive &&
                    _context.Products.Any(p => p.IsActive && p.FabricId == f.Id))
                .OrderBy(f => f.Name)
                .Select(f => new { id = f.Id, name = f.Name })
                .ToListAsync();

            return Json(items);
        }

        // GET: /CategoryNav/GetPatterns
        [HttpGet]
        public async Task<IActionResult> GetPatterns()
        {
            var items = await _context.PatternMasters
                .AsNoTracking()
                .Where(p => p.IsActive &&
                    _context.Products.Any(x => x.IsActive && x.PatternId == p.Id))
                .OrderBy(p => p.Name)
                .Select(p => new { id = p.Id, name = p.Name })
                .ToListAsync();

            return Json(items);
        }

        // GET: /CategoryNav/GetStyles
        [HttpGet]
        public async Task<IActionResult> GetStyles()
        {
            var items = await _context.StyleMasters
                .AsNoTracking()
                .Where(s => s.IsActive &&
                    _context.Products.Any(p => p.IsActive && p.StyleId == s.Id))
                .OrderBy(s => s.Name)
                .Select(s => new { id = s.Id, name = s.Name })
                .ToListAsync();

            return Json(items);
        }

        // GET: /CategoryNav/GetFits
        [HttpGet]
        public async Task<IActionResult> GetFits()
        {
            var items = await _context.FitMasters
                .AsNoTracking()
                .Where(f => f.IsActive &&
                    _context.Products.Any(p => p.IsActive && p.FitId == f.Id))
                .OrderBy(f => f.Name)
                .Select(f => new { id = f.Id, name = f.Name })
                .ToListAsync();

            return Json(items);
        }

        // Categories that have active products for the audience, plus their ancestors,
        // so a parent stays reachable when only its sub-categories hold products.
        private async Task<HashSet<int>> GetRelevantCategoryIdsAsync(List<TargetAudience>? audiences)
        {
            var productQuery = _context.Products.Where(p => p.IsActive);
            if (audiences != null)
                productQuery = productQuery.Where(p => audiences.Contains(p.TargetAudience));

            var withProducts = await productQuery.Select(p => p.CategoryId).Distinct().ToListAsync();

            var parentOf = (await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.ParentCategoryId })
                .ToListAsync())
                .ToDictionary(c => c.Id, c => c.ParentCategoryId);

            var relevant = new HashSet<int>();
            foreach (var id in withProducts)
            {
                int? current = id;
                while (current.HasValue && relevant.Add(current.Value))
                    current = parentOf.TryGetValue(current.Value, out var parent) ? parent : null;
            }
            return relevant;
        }
    }
}