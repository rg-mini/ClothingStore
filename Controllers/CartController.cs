using System.Text.RegularExpressions;
using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Models.Sales;
using ClothingStore.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    [Authorize] // must be logged in to use the cart
    public class CartController : Controller
    {
        private const string AddedMessage = "Added to cart successfully!";
        private static readonly Regex HexPattern = new("^#[0-9A-Fa-f]{6}$");

        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPricingService _pricing;

        public CartController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IPricingService pricing)
        {
            _context = context;
            _userManager = userManager;
            _pricing = pricing;
        }

        // GET: /Cart
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Include(c => c.Product).ThenInclude(p => p!.Variants)
                .Where(c => c.UserId == userId)
                .OrderBy(c => c.Id)
                .ToListAsync();

            var campaigns = await GetActiveCampaignsAsync();
            var pricingByProductId = cartItems
                .Where(c => c.Product != null)
                .Select(c => c.Product!)
                .Distinct()
                .ToDictionary(p => p.Id, p => _pricing.GetPricing(p, campaigns));

            ViewData["Pricing"] = pricingByProductId;

            // Per-line problems and stock limits (same rules checkout uses).
            var problems = new Dictionary<int, string>();
            var available = new Dictionary<int, int>();
            foreach (var item in cartItems)
            {
                var problem = CartRules.GetProblem(item, item.Quantity);
                if (problem != null) problems[item.Id] = problem;
                available[item.Id] = CartRules.AvailableStock(item);
            }
            ViewData["Problems"] = problems;
            ViewData["Available"] = available;

            return View(cartItems);
        }

        // POST: /Cart/AddToCart  (Product Details page: normal form post)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCart(int productId, int quantity, int? variantId)
        {
            var outcome = await AddToCartCoreAsync(productId, quantity, variantId);

            if (outcome.NotFound) return NotFound();

            if (!outcome.Success)
            {
                // Problems are shown on the Details page, where the customer can fix the selection.
                TempData["Error"] = outcome.Message;
                return RedirectToAction("Details", "Products", new { id = productId, area = "" });
            }

            // Shown once, as a toast, by the layout. It is not left on the Details page.
            TempData["Toast"] = AddedMessage;
            return RedirectToAction("Index", "Products", new { area = "" });
        }

        // POST: /Cart/AddToCartAjax  (quick-add popup on product cards: no page change)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddToCartAjax(int productId, int quantity, int? variantId)
        {
            var outcome = await AddToCartCoreAsync(productId, quantity, variantId);

            if (!outcome.Success)
                return Json(new { success = false, message = outcome.Message });

            return Json(new { success = true, message = outcome.Message, cartCount = await GetCartCountAsync() });
        }

        // GET: /Cart/QuickAddOptions?productId=5  (what the popup shows: sizes, colors, stock per combination)
        [HttpGet]
        public async Task<IActionResult> QuickAddOptions(int productId)
        {
            var product = await _context.Products
                .Include(p => p.Variants).ThenInclude(v => v.SizeMaster)
                .Include(p => p.Variants).ThenInclude(v => v.ColorMaster)
                .Include(p => p.Images)
                .AsSplitQuery()
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product is null || !product.IsActive)
                return Json(new { success = false, message = "This product is no longer available." });

            var pricing = _pricing.GetPricing(product, await GetActiveCampaignsAsync());

            string? imageUrl = product.Images
                .OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).ThenBy(i => i.Id)
                .Select(i => i.ImageUrl).FirstOrDefault() ?? product.ImageUrl;

            var variants = product.Variants
                .Select(v => new { id = v.Id, sizeId = v.SizeId, colorId = v.ColorId, stock = v.Stock })
                .ToList();

            var sizes = product.Variants
                .Where(v => v.SizeMaster != null).Select(v => v.SizeMaster!)
                .DistinctBy(s => s.Id).OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .Select(s => new { id = s.Id, name = s.Name })
                .ToList();

            var colors = product.Variants
                .Where(v => v.ColorMaster != null).Select(v => v.ColorMaster!)
                .DistinctBy(c => c.Id).OrderBy(c => c.Name)
                .Select(c => new { id = c.Id, name = c.Name, hex = c.HexCode != null && HexPattern.IsMatch(c.HexCode) ? c.HexCode : null })
                .ToList();

            return Json(new
            {
                success = true,
                productId = product.Id,
                name = product.Name,
                imageUrl,
                priceText = pricing.FinalPrice.ToString("C"),
                originalPriceText = pricing.IsOnSale ? pricing.OriginalPrice.ToString("C") : null,
                discountPercentage = pricing.IsOnSale ? pricing.DiscountPercentage : (decimal?)null,
                hasVariants = variants.Count > 0,
                hasSizes = sizes.Count > 0,
                hasColors = colors.Count > 0,
                stock = product.StockQuantity,   // only used when the product has no variants
                sizes,
                colors,
                variants
            });
        }

        // POST: /Cart/UpdateQuantity
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateQuantity(int cartItemId, int quantity)
        {
            var userId = _userManager.GetUserId(User);

            var item = await _context.CartItems
                .Include(c => c.Product).ThenInclude(p => p!.Variants)
                .FirstOrDefaultAsync(c => c.Id == cartItemId && c.UserId == userId);

            if (item is null) return NotFound();

            if (quantity < 1)
            {
                _context.CartItems.Remove(item);
            }
            else
            {
                int available = CartRules.AvailableStock(item);

                if (available <= 0)
                {
                    TempData["Error"] = "This item is out of stock. Remove it from your cart.";
                    return RedirectToAction(nameof(Index));
                }

                if (quantity > available)
                {
                    quantity = available;
                    TempData["Error"] = $"Only {available} available. Quantity adjusted.";
                }

                item.Quantity = quantity;
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/Remove
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int cartItemId)
        {
            var userId = _userManager.GetUserId(User);

            var item = await _context.CartItems
                .FirstOrDefaultAsync(c => c.Id == cartItemId && c.UserId == userId);

            if (item is not null)
            {
                _context.CartItems.Remove(item);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // POST: /Cart/QuickAdd  (product cards: adds products with no options at once; others open the popup)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> QuickAdd(int productId)
        {
            var userId = _userManager.GetUserId(User);

            var product = await _context.Products
                .Include(p => p.Variants)
                .FirstOrDefaultAsync(p => p.Id == productId && p.IsActive);

            if (product is null)
                return Json(new { success = false, message = "Product not found." });

            if (product.Variants.Any())
            {
                // Needs a size/color: the page opens the popup. redirectUrl is only a fallback.
                return Json(new
                {
                    success = false,
                    needsOptions = true,
                    redirectUrl = Url.Action("Details", "Products", new { id = productId, area = "" })
                });
            }

            if (product.StockQuantity < 1)
                return Json(new { success = false, message = "Out of stock." });

            var existingItem = await _context.CartItems
                .FirstOrDefaultAsync(c => c.UserId == userId && c.ProductId == productId && c.VariantId == null);

            int inCart = existingItem?.Quantity ?? 0;
            if (inCart + 1 > product.StockQuantity)
                return Json(new { success = false, message = "You already have all available stock in your cart." });

            if (existingItem is not null)
            {
                existingItem.Quantity += 1;
            }
            else
            {
                _context.CartItems.Add(new CartItem
                {
                    UserId = userId!,
                    ProductId = productId,
                    Quantity = 1
                });
            }

            await _context.SaveChangesAsync();
            return Json(new { success = true, message = AddedMessage, cartCount = await GetCartCountAsync() });
        }

        // ----- shared logic -----

        private sealed record AddOutcome(bool Success, string Message, bool NotFound = false);

        // One place that validates and adds a line. Used by AddToCart (Details page) and AddToCartAjax (popup).
        private async Task<AddOutcome> AddToCartCoreAsync(int productId, int quantity, int? variantId)
        {
            var userId = _userManager.GetUserId(User);

            var product = await _context.Products
                .Include(p => p.Variants)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (product is null || !product.IsActive)
                return new AddOutcome(false, "This product is no longer available.", NotFound: true);

            if (quantity < 1) quantity = 1;

            ProductVariant? variant = null;
            int available;

            if (product.Variants.Any())
            {
                if (variantId is null) return new AddOutcome(false, "Please select a size/color option.");

                // Looked up inside THIS product's variants, so a variant of another product is rejected.
                variant = product.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                if (variant is null) return new AddOutcome(false, "Selected option is not available.");

                available = variant.Stock;
            }
            else
            {
                if (variantId is not null) return new AddOutcome(false, "Selected option is not available.");
                available = product.StockQuantity;
            }

            int? chosenVariantId = variant?.Id;

            var existingItem = await _context.CartItems.FirstOrDefaultAsync(c =>
                c.UserId == userId && c.ProductId == productId && c.VariantId == chosenVariantId);

            int inCart = existingItem?.Quantity ?? 0;

            if (available <= 0)
                return new AddOutcome(false, "Sorry, that option is out of stock.");

            // Stock is checked against what is already in the cart, not just the new quantity.
            if ((long)inCart + quantity > available)
            {
                int canAdd = Math.Max(0, available - inCart);
                return new AddOutcome(false, canAdd == 0
                    ? $"You already have all {available} available in your cart."
                    : $"Only {canAdd} more can be added ({inCart} already in your cart, {available} available).");
            }

            if (existingItem is not null)
            {
                existingItem.Quantity += quantity;
            }
            else
            {
                _context.CartItems.Add(new CartItem
                {
                    UserId = userId!,
                    ProductId = productId,
                    VariantId = chosenVariantId,
                    Quantity = quantity,
                    Size = NullIfEmpty(variant?.Size),
                    Color = NullIfEmpty(variant?.Color)
                });
            }

            await _context.SaveChangesAsync();
            return new AddOutcome(true, AddedMessage);
        }

        private async Task<int> GetCartCountAsync()
        {
            var userId = _userManager.GetUserId(User);
            return await _context.CartItems
                .Where(c => c.UserId == userId)
                .SumAsync(c => (int?)c.Quantity) ?? 0;
        }

        private async Task<List<SaleCampaign>> GetActiveCampaignsAsync()
        {
            var now = DateTime.UtcNow;
            return await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
                .ToListAsync();
        }

        private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
    }
}