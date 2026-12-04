using System.Text;
using System.Text.Json;
using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.Services.Payments;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Controllers
{
    [Authorize]
    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IRazorpayGateway _gateway;
        private readonly OrderPaymentService _payments;
        private readonly ILogger<PaymentController> _log;

        public PaymentController(ApplicationDbContext context, UserManager<ApplicationUser> userManager,
            IRazorpayGateway gateway, OrderPaymentService payments, ILogger<PaymentController> log)
        {
            _context = context;
            _userManager = userManager;
            _gateway = gateway;
            _payments = payments;
            _log = log;
        }

        // GET: /Payment/Pay/5   (opens the Razorpay popup for this order)
        public async Task<IActionResult> Pay(int id)
        {
            var userId = _userManager.GetUserId(User);
            var order = await _context.Orders.Include(o => o.Payments)
                .FirstOrDefaultAsync(o => o.Id == id && o.UserId == userId);
            if (order is null) return NotFound();

            if (order.PaymentMethod != PaymentMethod.Razorpay || order.PaymentStatus == PaymentStatus.Paid)
                return RedirectToAction("Confirmation", "Checkout", new { id });

            if (order.Status == OrderStatus.Cancelled)
            {
                TempData["Error"] = "This order was cancelled because the payment was not completed.";
                return RedirectToAction("Index", "Orders");
            }

            var payment = order.Payments.OrderByDescending(p => p.Id).FirstOrDefault();
            if (payment is null) return NotFound();

            var user = await _userManager.GetUserAsync(User);

            return View(new PayViewModel
            {
                OrderId = order.Id,
                KeyId = _gateway.KeyId,
                RazorpayOrderId = payment.RazorpayOrderId,
                AmountPaise = OrderPaymentService.ToPaise(payment.Amount),
                Currency = payment.Currency,
                AmountDisplay = payment.Amount.ToString("C"),
                CustomerName = user?.FullName,
                CustomerEmail = user?.Email,
                CustomerPhone = user?.PhoneNumber,
                IsTest = !_gateway.IsLive
            });
        }

        // POST: /Payment/Verify   (called by the page after the popup reports success)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Verify(string razorpay_payment_id, string razorpay_order_id, string razorpay_signature)
        {
            var payment = await FindOwnPaymentAsync(razorpay_order_id);
            if (payment is null) return Json(new { success = false, message = "Payment not found." });

            // 1. The signature proves this payment id really belongs to this Razorpay order.
            if (!_gateway.VerifyPaymentSignature(razorpay_order_id, razorpay_payment_id, razorpay_signature))
            {
                _log.LogWarning("Invalid payment signature for order {OrderId}.", payment.OrderId);
                return Json(new { success = false, message = "We could not verify this payment." });
            }

            // 2. Razorpay is asked directly for the amount and status before anything is marked Paid.
            var (outcome, orderId) = await _payments.ConfirmAsync(razorpay_order_id, razorpay_payment_id, HttpContext.RequestAborted);

            return outcome switch
            {
                PaymentOutcome.Paid or PaymentOutcome.AlreadyPaid =>
                    Json(new { success = true, redirectUrl = Url.Action("Confirmation", "Checkout", new { id = orderId }) }),
                PaymentOutcome.Pending =>
                    Json(new { success = false, pending = true, message = "Your payment is being confirmed. Check My Orders in a minute." }),
                _ =>
                    Json(new { success = false, message = "The payment could not be confirmed. If money was deducted, it will be refunded by your bank." })
            };
        }

        // POST: /Payment/Failed   (the popup reported a failed attempt; Razorpay itself is asked what happened)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Failed(string razorpay_order_id, string? razorpay_payment_id, string? reason)
        {
            var payment = await FindOwnPaymentAsync(razorpay_order_id);
            if (payment is null || string.IsNullOrWhiteSpace(razorpay_payment_id)) return Json(new { success = false });

            try
            {
                var gp = await _gateway.GetPaymentAsync(razorpay_payment_id, HttpContext.RequestAborted);
                if (gp is { Status: "failed" } && gp.OrderId == razorpay_order_id)
                    await _payments.ApplyAsync(gp, reason, HttpContext.RequestAborted);
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Could not record a failed payment attempt.");
            }
            return Json(new { success = true });
        }

        // POST: /Payment/Cancel   (the customer gives up: order cancelled, stock returned)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int orderId)
        {
            var userId = _userManager.GetUserId(User);
            bool mine = await _context.Orders.AnyAsync(o => o.Id == orderId && o.UserId == userId);
            if (!mine) return NotFound();

            bool cancelled = await _payments.CancelUnpaidAsync(orderId);
            TempData[cancelled ? "Success" : "Error"] = cancelled
                ? "Your order was cancelled and no payment was taken."
                : "This order can no longer be cancelled.";
            return RedirectToAction("Index", "Products");
        }

        // POST: /Payment/Webhook   (Razorpay -> server; settles payments the customer's browser never reported)
        [AllowAnonymous]
        [IgnoreAntiforgeryToken]
        [HttpPost]
        public async Task<IActionResult> Webhook()
        {
            using var reader = new StreamReader(Request.Body, Encoding.UTF8);
            string body = await reader.ReadToEndAsync();
            string signature = Request.Headers["X-Razorpay-Signature"].ToString();

            if (!_gateway.VerifyWebhookSignature(body, signature))
                return BadRequest();

            try
            {
                using var doc = JsonDocument.Parse(body);
                string? ev = doc.RootElement.GetProperty("event").GetString();

                if (ev is "payment.captured" or "order.paid" or "payment.failed")
                {
                    var entity = doc.RootElement.GetProperty("payload").GetProperty("payment").GetProperty("entity");
                    string? reason = entity.TryGetProperty("error_description", out var d) && d.ValueKind == JsonValueKind.String
                        ? d.GetString() : null;

                    await _payments.ApplyAsync(GatewayPayment.FromJson(entity), reason, HttpContext.RequestAborted);
                }
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "Webhook processing failed.");
                return StatusCode(500);   // Razorpay retries
            }

            return Ok();
        }

        private async Task<Payment?> FindOwnPaymentAsync(string? razorpayOrderId)
        {
            if (string.IsNullOrWhiteSpace(razorpayOrderId)) return null;
            var userId = _userManager.GetUserId(User);
            return await _context.Payments.AsNoTracking()
                .FirstOrDefaultAsync(p => p.RazorpayOrderId == razorpayOrderId && p.Order!.UserId == userId);
        }
    }
}