using ClothingStore.Data;
using ClothingStore.Extensions;
using ClothingStore.Models;
using ClothingStore.Models.Pagination;
using ClothingStore.Models.Sales;
using ClothingStore.Services;
using ClothingStore.Services.Pagination;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClothingStore.ViewModels;
namespace ClothingStore.Controllers
{
    public class ProductsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _pagination;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPricingService _pricing;
        private readonly ISimilarProductService _similar;

        public ProductsController(ApplicationDbContext context, IPaginationService pagination, UserManager<ApplicationUser> userManager, IPricingService pricing, ISimilarProductService similar)
        {
            _context = context;
            _pagination = pagination;
            _userManager = userManager;
            _pricing = pricing;
            _similar = similar;
        }

        private async Task<List<int>> GetCategoryAndDescendantIdsAsync(IEnumerable<int> rootIds)
        {
            var pairs = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.ParentCategoryId })
                .ToListAsync();

            var result = new HashSet<int>();
            var queue = new Queue<int>(rootIds);
            while (queue.Count > 0)
            {
                var id = queue.Dequeue();
                if (!result.Add(id)) continue;
                foreach (var child in pairs.Where(p => p.ParentCategoryId == id))
                    queue.Enqueue(child.Id);
            }
            return result.ToList();
        }

        private IQueryable<Product> BuildQuery(List<int>? categoryIds, List<TargetAudience>? audiences, ProductAttributeFilter attrs, string? search)
        {
            var query = _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants).ThenInclude(v => v.SizeMaster)
                .Include(p => p.Variants).ThenInclude(v => v.ColorMaster)
                .Include(p => p.Images)
                .AsSplitQuery()
                .Where(p => p.IsActive)
                .AsQueryable();

            if (categoryIds != null)
                query = query.Where(p => categoryIds.Contains(p.CategoryId));

            if (audiences != null)
                query = query.Where(p => audiences.Contains(p.TargetAudience));

            var fabricIds = attrs.FabricIds; var patternIds = attrs.PatternIds;
            var styleIds = attrs.StyleIds; var fitIds = attrs.FitIds;

            if (fabricIds.Count > 0) query = query.Where(p => p.FabricId != null && fabricIds.Contains(p.FabricId.Value));
            if (patternIds.Count > 0) query = query.Where(p => p.PatternId != null && patternIds.Contains(p.PatternId.Value));
            if (styleIds.Count > 0) query = query.Where(p => p.StyleId != null && styleIds.Contains(p.StyleId.Value));
            if (fitIds.Count > 0) query = query.Where(p => p.FitId != null && fitIds.Contains(p.FitId.Value));

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(p => p.Name.Contains(search) || (p.Description != null && p.Description.Contains(search)));

            return query.OrderByDescending(p => p.CreatedAt).ThenByDescending(p => p.Id);
        }

        private static List<int> Clean(int[]? ids) => (ids ?? Array.Empty<int>()).Distinct().ToList();

        // "Men", "Kids" etc. A group like Kids expands to Boys + Girls. Invalid values are ignored.
        private static (List<string> Keys, List<TargetAudience>? Audiences) ResolveAudiences(string[]? audience)
        {
            var keys = (audience ?? Array.Empty<string>())
                .Select(a => AudienceFilter.Normalize(a))
                .Where(k => k != null)
                .Select(k => k!)
                .Distinct()
                .ToList();

            var list = keys.SelectMany(k => AudienceFilter.Parse(k) ?? new List<TargetAudience>()).Distinct().ToList();
            return (keys, list.Count == 0 ? null : list);
        }
        public async Task<IActionResult> Index(int[]? categoryId, string[]? audience,
            int[]? fabricId, int[]? patternId, int[]? styleId, int[]? fitId, string? search)
        {
            var categoryIdsPicked = Clean(categoryId);
            var (audienceKeys, audiences) = ResolveAudiences(audience);
            var attrs = new ProductAttributeFilter(Clean(fabricId), Clean(patternId), Clean(styleId), Clean(fitId));

            var categoryIds = categoryIdsPicked.Count > 0 ? await GetCategoryAndDescendantIdsAsync(categoryIdsPicked) : null;
            var query = BuildQuery(categoryIds, audiences, attrs, search);
            var result = await _pagination.PaginateAsync(query, page: 1, requestedPageSize: null);

            // ----- category choices (unchanged logic) -----
            var productsForAudience = _context.Products.Where(p => p.IsActive);
            if (audiences != null)
                productsForAudience = productsForAudience.Where(p => audiences.Contains(p.TargetAudience));
            var usedCategoryIds = await productsForAudience.Select(p => p.CategoryId).Distinct().ToListAsync();

            var parentLookup = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.ParentCategoryId })
                .ToDictionaryAsync(c => c.Id, c => c.ParentCategoryId);

            var visibleIds = new HashSet<int>(categoryIdsPicked);
            foreach (var id in usedCategoryIds)
            {
                int? current = id;
                while (current.HasValue && visibleIds.Add(current.Value))
                    current = parentLookup.TryGetValue(current.Value, out var parentId) ? parentId : null;
            }

            ViewBag.Categories = await _context.Categories
                .Where(c => visibleIds.Contains(c.Id))
                .OrderBy(c => c.Name)
                .ToListAsync();

            // ----- fabric / pattern / style / fit choices -----
            ViewBag.FabricOptions = await FabricOptionsAsync(attrs.FabricIds);
            ViewBag.PatternOptions = await PatternOptionsAsync(attrs.PatternIds);
            ViewBag.StyleOptions = await StyleOptionsAsync(attrs.StyleIds);
            ViewBag.FitOptions = await FitOptionsAsync(attrs.FitIds);
            ViewBag.Attrs = attrs;

            ViewBag.SelectedCategoryIds = categoryIdsPicked;
            ViewBag.SelectedAudiences = audienceKeys;
            ViewBag.Search = search;
            ViewData["WishlistedProductIds"] = await GetWishlistedIdsAsync();
            ViewData["ActiveCampaigns"] = await GetActiveCampaignsAsync();

            string itemsHtml = await this.RenderPartialToStringAsync("_ProductCards", result.Items);

            ViewBag.InfiniteScroll = new InfiniteScrollViewModel
            {
                LoadMoreUrl = Url.Action(nameof(LoadMore), new
                {
                    categoryId = categoryIdsPicked,
                    audience = audienceKeys,
                    fabricId = attrs.FabricIds,
                    patternId = attrs.PatternIds,
                    styleId = attrs.StyleIds,
                    fitId = attrs.FitIds,
                    search
                }) ?? string.Empty,
                HasMore = result.HasMore,
                ItemsHtml = itemsHtml
            };

            return View();
        }

        public async Task<IActionResult> LoadMore(int page, int[]? categoryId, string[]? audience,
            int[]? fabricId, int[]? patternId, int[]? styleId, int[]? fitId, string? search)
        {
            var (_, audiences) = ResolveAudiences(audience);
            var picked = Clean(categoryId);
            var attrs = new ProductAttributeFilter(Clean(fabricId), Clean(patternId), Clean(styleId), Clean(fitId));
            var categoryIds = picked.Count > 0 ? await GetCategoryAndDescendantIdsAsync(picked) : null;
            var query = BuildQuery(categoryIds, audiences, attrs, search);

            var result = await _pagination.PaginateAsync(query, page, requestedPageSize: null);
            ViewData["WishlistedProductIds"] = await GetWishlistedIdsAsync();
            ViewData["ActiveCampaigns"] = await GetActiveCampaignsAsync();
            Response.Headers["X-Has-More"] = result.HasMore.ToString().ToLower();

            return PartialView("_ProductCards", result.Items);
        }

        // Active choices that have at least one active product, plus any the shopper already picked.
        private async Task<List<FilterOption>> FabricOptionsAsync(List<int> picked) =>
            await _context.FabricMasters.AsNoTracking()
                .Where(f => picked.Contains(f.Id) || (f.IsActive && _context.Products.Any(p => p.IsActive && p.FabricId == f.Id)))
                .OrderBy(f => f.Name).Select(f => new FilterOption(f.Id, f.Name)).ToListAsync();

        private async Task<List<FilterOption>> PatternOptionsAsync(List<int> picked) =>
            await _context.PatternMasters.AsNoTracking()
                .Where(f => picked.Contains(f.Id) || (f.IsActive && _context.Products.Any(p => p.IsActive && p.PatternId == f.Id)))
                .OrderBy(f => f.Name).Select(f => new FilterOption(f.Id, f.Name)).ToListAsync();

        private async Task<List<FilterOption>> StyleOptionsAsync(List<int> picked) =>
            await _context.StyleMasters.AsNoTracking()
                .Where(f => picked.Contains(f.Id) || (f.IsActive && _context.Products.Any(p => p.IsActive && p.StyleId == f.Id)))
                .OrderBy(f => f.Name).Select(f => new FilterOption(f.Id, f.Name)).ToListAsync();

        private async Task<List<FilterOption>> FitOptionsAsync(List<int> picked) =>
            await _context.FitMasters.AsNoTracking()
                .Where(f => picked.Contains(f.Id) || (f.IsActive && _context.Products.Any(p => p.IsActive && p.FitId == f.Id)))
                .OrderBy(f => f.Name).Select(f => new FilterOption(f.Id, f.Name)).ToListAsync();



        // GET: /Products/Similar/5   (HTML fragment for the "similar items" popup)
        [HttpGet]
        public async Task<IActionResult> Similar(int id)
        {
            var result = await _similar.GetSimilarAsync(id, 6, HttpContext.RequestAborted);
            if (result is null) return NotFound();

            ViewData["WishlistedProductIds"] = await GetWishlistedIdsAsync();
            ViewData["ActiveCampaigns"] = await GetActiveCampaignsAsync();
            ViewData["CardIdPrefix"] = "sim-";            // keeps carousel ids unique while the page behind has the same product
            ViewData["SourceName"] = result.Source.Name;

            return PartialView("_SimilarItems", result.Items);
        }

        // GET: /Products/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .Include(p => p.Variants).ThenInclude(v => v.SizeMaster)
                .Include(p => p.Variants).ThenInclude(v => v.ColorMaster)
                .Include(p => p.Images)
                .AsSplitQuery()
                .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);

            if (product is null) return NotFound();
            ViewData["WishlistedProductIds"] = await GetWishlistedIdsAsync();
            ViewData["Pricing"] = _pricing.GetPricing(product, await GetActiveCampaignsAsync());
            return View(product);
        }

        private async Task<HashSet<int>> GetWishlistedIdsAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (userId is null) return new HashSet<int>();

            return (await _context.Wishlists
                .Where(w => w.UserId == userId)
                .Select(w => w.ProductId)
                .ToListAsync())
                .ToHashSet();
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