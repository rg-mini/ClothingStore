using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Models.Sales;
using ClothingStore.Services;
using ClothingStore.Services.Payments;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ClothingStore.Controllers
{
    [Authorize]
    public class CheckoutController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IPricingService _pricing;
        private readonly IRazorpayGateway _gateway;
        private readonly ILogger<CheckoutController> _logger;

        public CheckoutController(ApplicationDbContext context, UserManager<ApplicationUser> userManager, IPricingService pricing, IRazorpayGateway gateway, ILogger<CheckoutController> logger)
        {
            _context = context;
            _userManager = userManager;
            _pricing = pricing;
            _gateway = gateway;
            _logger = logger;
        }
        private async Task<List<SaleCampaign>> GetActiveCampaignsAsync()
        {
            var now = DateTime.UtcNow;
            return await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .Where(c => c.IsActive && c.StartDate <= now && c.EndDate >= now)
                .ToListAsync();
        }
        // GET: /Checkout
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Include(c => c.Product).ThenInclude(p => p!.Variants)
                .Where(c => c.UserId == userId)
                .ToListAsync();

            if (!cartItems.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            if (cartItems.Any(c => CartRules.GetProblem(c, c.Quantity) != null))
            {
                TempData["Error"] = "Some items in your cart need attention before you can check out.";
                return RedirectToAction("Index", "Cart");
            }

            var campaigns = await GetActiveCampaignsAsync();
            var vm = new CheckoutViewModel
            {
                Items = cartItems.Select(c => new CheckoutItem
                {
                    ProductName = c.Product!.Name + LineLabel(c),
                    Price = _pricing.GetPricing(c.Product, campaigns).FinalPrice,
                    Quantity = c.Quantity
                }).ToList()
            };

            return View(vm);
        }

        // POST: /Checkout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(CheckoutViewModel vm)
        {
            var userId = _userManager.GetUserId(User);

            var cartItems = await _context.CartItems
                .Include(c => c.Product).ThenInclude(p => p!.Variants)
                .Where(c => c.UserId == userId)
                .ToListAsync();

            if (!cartItems.Any())
            {
                TempData["Error"] = "Your cart is empty.";
                return RedirectToAction("Index", "Cart");
            }

            // Re-check every line against CURRENT stock before touching anything.
            if (cartItems.Any(c => CartRules.GetProblem(c, c.Quantity) != null))
            {
                TempData["Error"] = "Some items in your cart changed or are no longer available. Please review your cart.";
                return RedirectToAction("Index", "Cart");
            }

            var campaigns = await GetActiveCampaignsAsync();

            if (!Enum.IsDefined(vm.PaymentMethod))
                ModelState.AddModelError(nameof(vm.PaymentMethod), "Please choose a payment method.");

            if (!ModelState.IsValid)
            {
                vm.Items = cartItems.Select(c => new CheckoutItem
                {
                    ProductName = c.Product!.Name + LineLabel(c),
                    Price = _pricing.GetPricing(c.Product, campaigns).FinalPrice,
                    Quantity = c.Quantity
                }).ToList();
                return View(vm);
            }

            var order = new Order
            {
                UserId = userId!,
                OrderDate = DateTime.UtcNow,
                Status = OrderStatus.Pending,
                ShippingAddress = vm.ShippingAddress,
                ShippingCity = vm.ShippingCity,
                ShippingPostalCode = vm.ShippingPostalCode,
                PaymentMethod = vm.PaymentMethod,
                PaymentStatus = PaymentStatus.Pending,
                TotalAmount = cartItems.Sum(c => _pricing.GetPricing(c.Product!, campaigns).FinalPrice * c.Quantity)
            };

            foreach (var item in cartItems)
            {
                var variant = CartRules.FindVariant(item);

                // Size/color/price are copied onto the order line, so later changes never rewrite history.
                order.OrderItems.Add(new OrderItem
                {
                    ProductId = item.ProductId,
                    VariantId = variant?.Id,
                    ProductName = item.Product!.Name,
                    Size = NullIfEmpty(variant?.Size ?? item.Size),
                    Color = NullIfEmpty(variant?.Color ?? item.Color),
                    Quantity = item.Quantity,
                    UnitPrice = _pricing.GetPricing(item.Product, campaigns).FinalPrice
                });
            }

            // Online payment: ask Razorpay for a payment order FIRST. If it is down, nothing has changed yet.
            if (order.PaymentMethod == PaymentMethod.Razorpay)
            {
                try
                {
                    string rzpOrderId = await _gateway.CreateOrderAsync(
                        OrderPaymentService.ToPaise(order.TotalAmount),
                        "rcpt_" + Guid.NewGuid().ToString("N")[..20]);

                    order.Payments.Add(new Payment
                    {
                        Amount = order.TotalAmount,
                        Currency = "INR",
                        Status = PaymentStatus.Pending,
                        RazorpayOrderId = rzpOrderId,
                        CreatedAt = DateTime.UtcNow
                    });
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Could not create a Razorpay order at checkout.");
                    TempData["Error"] = HttpContext.RequestServices.GetRequiredService<IWebHostEnvironment>().IsDevelopment()
                                        ? "Online payment unavailable: " + ex.Message
                                        : "Online payment is unavailable right now. Please try again, or choose Cash on Delivery.";
                    return RedirectToAction("Index", "Cart");
                }
            }

            await using var tx = await _context.Database.BeginTransactionAsync();

            // Atomic stock decrement. The WHERE makes sure stock can never go below zero,
            // even if two customers check out the last unit at the same moment.
            foreach (var group in cartItems.Where(c => c.VariantId != null).GroupBy(c => c.VariantId!.Value))
            {
                int variantId = group.Key;
                int qty = group.Sum(c => c.Quantity);

                int rows = await _context.ProductVariants
                    .Where(v => v.Id == variantId && v.Stock >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.Stock, v => v.Stock - qty));

                if (rows == 0)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Sorry, an item sold out while you were checking out. Please review your cart.";
                    return RedirectToAction("Index", "Cart");
                }
            }

            foreach (var group in cartItems.Where(c => c.VariantId == null).GroupBy(c => c.ProductId))
            {
                int productId = group.Key;
                int qty = group.Sum(c => c.Quantity);

                int rows = await _context.Products
                    .Where(p => p.Id == productId && p.StockQuantity >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));

                if (rows == 0)
                {
                    await tx.RollbackAsync();
                    TempData["Error"] = "Sorry, an item sold out while you were checking out. Please review your cart.";
                    return RedirectToAction("Index", "Cart");
                }
            }

            _context.Orders.Add(order);
            _context.CartItems.RemoveRange(cartItems);
            await _context.SaveChangesAsync();
            await tx.CommitAsync();

            // COD is done. Online orders continue to the payment page.
            return order.PaymentMethod == PaymentMethod.Razorpay
                ? RedirectToAction("Pay", "Payment", new { id = order.Id })
                : RedirectToAction("Confirmation", new { id = order.Id });
        }

        private static string LineLabel(CartItem item)
        {
            var variant = CartRules.FindVariant(item);
            var parts = new[] { variant?.Size ?? item.Size, variant?.Color ?? item.Color }
                .Where(s => !string.IsNullOrWhiteSpace(s));
            var label = string.Join(" / ", parts);
            return label.Length == 0 ? "" : $" ({label})";
        }

        private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;

        // GET: /Checkout/Confirmation/5
        public async Task<IActionResult> Confirmation(int id)
        {
            var userId = _userManager.GetUserId(User);

            var order = await _context.Orders
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);

            if (order is null) return NotFound();
            if (order.PaymentMethod == PaymentMethod.Razorpay && order.PaymentStatus != PaymentStatus.Paid)
            {
                if (order.Status == OrderStatus.Cancelled)
                {
                    TempData["Error"] = "This order was cancelled because the payment was not completed.";
                    return RedirectToAction("Index", "Orders");
                }
                return RedirectToAction("Pay", "Payment", new { id = order.Id });
            }

            return View(order);
        }
    }
}