using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClothingStore.Services.Payments
{
    public enum PaymentOutcome { Paid, AlreadyPaid, Failed, Pending, Rejected, NotFound }

    // The one place that changes payment state and returns stock. Used by the controller, the webhook and the cleanup job.
    public class OrderPaymentService
    {
        private readonly ApplicationDbContext _context;
        private readonly IRazorpayGateway _gateway;
        private readonly ILogger<OrderPaymentService> _log;

        public OrderPaymentService(ApplicationDbContext context, IRazorpayGateway gateway, ILogger<OrderPaymentService> log)
        {
            _context = context;
            _gateway = gateway;
            _log = log;
        }

        public static long ToPaise(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

        // Called after the checkout popup reports success (signature already verified by the controller).
        public async Task<(PaymentOutcome Outcome, int? OrderId)> ConfirmAsync(string rzpOrderId, string rzpPaymentId, CancellationToken ct = default)
        {
            var payment = await _context.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.RazorpayOrderId == rzpOrderId, ct);
            if (payment is null) return (PaymentOutcome.NotFound, null);
            if (payment.Status == PaymentStatus.Paid) return (PaymentOutcome.AlreadyPaid, payment.OrderId);

            GatewayPayment? gp;
            try
            {
                gp = await _gateway.GetPaymentAsync(rzpPaymentId, ct);
                if (gp is { Status: "authorized" })
                    gp = await _gateway.CaptureAsync(rzpPaymentId, gp.AmountPaise, ct) ?? gp;
            }
            catch (Exception ex)
            {
                _log.LogWarning(ex, "Could not confirm payment {PaymentId} with Razorpay; the webhook will settle it.", rzpPaymentId);
                return (PaymentOutcome.Pending, payment.OrderId);
            }

            if (gp is null) return (PaymentOutcome.Pending, payment.OrderId);
            if (gp.OrderId != rzpOrderId)
            {
                _log.LogWarning("Payment {PaymentId} belongs to a different Razorpay order.", rzpPaymentId);
                return (PaymentOutcome.Rejected, payment.OrderId);
            }

            return (await ApplyAsync(gp, null, ct), payment.OrderId);
        }

        // Applies what Razorpay says about a payment (from the API or a webhook) to our records. Safe to call repeatedly.
        public async Task<PaymentOutcome> ApplyAsync(GatewayPayment gp, string? failureReason, CancellationToken ct = default)
        {
            var payment = await _context.Payments.Include(p => p.Order)
                .FirstOrDefaultAsync(p => p.RazorpayOrderId == gp.OrderId, ct);
            if (payment?.Order is null) return PaymentOutcome.NotFound;
            if (payment.Status == PaymentStatus.Paid) return PaymentOutcome.AlreadyPaid;

            if (gp.AmountPaise != ToPaise(payment.Amount))
            {
                _log.LogError("Amount mismatch on order {OrderId}: expected {Expected}, Razorpay says {Actual}.",
                    payment.OrderId, ToPaise(payment.Amount), gp.AmountPaise);
                return PaymentOutcome.Rejected;
            }

            switch (gp.Status)
            {
                case "captured":
                    payment.Status = PaymentStatus.Paid;
                    payment.RazorpayPaymentId = gp.Id;
                    payment.Instrument = gp.Method;
                    payment.PaidAt = DateTime.UtcNow;
                    payment.FailureReason = null;
                    payment.Order.PaymentStatus = PaymentStatus.Paid;
                    if (payment.Order.Status == OrderStatus.Cancelled)
                        _log.LogWarning("Order {OrderId} was cancelled but payment {PaymentId} arrived. Refund it in the Razorpay dashboard.", payment.OrderId, gp.Id);
                    await _context.SaveChangesAsync(ct);
                    return PaymentOutcome.Paid;

                case "failed":
                    payment.Status = PaymentStatus.Failed;
                    payment.RazorpayPaymentId = gp.Id;
                    payment.Instrument = gp.Method;
                    payment.FailureReason = Truncate(failureReason ?? "Payment failed.", 300);
                    if (payment.Order.Status != OrderStatus.Cancelled) payment.Order.PaymentStatus = PaymentStatus.Failed;
                    await _context.SaveChangesAsync(ct);
                    return PaymentOutcome.Failed;

                default:
                    return PaymentOutcome.Pending;
            }
        }

        // Cancels an UNPAID online order and returns its stock. Only the first call does anything.
        public async Task<bool> CancelUnpaidAsync(int orderId, CancellationToken ct = default)
        {
            await using var tx = await _context.Database.BeginTransactionAsync(ct);

            int rows = await _context.Orders
                .Where(o => o.Id == orderId && o.PaymentMethod == PaymentMethod.Razorpay
                            && o.Status != OrderStatus.Cancelled && o.PaymentStatus != PaymentStatus.Paid)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(o => o.Status, OrderStatus.Cancelled)
                    .SetProperty(o => o.PaymentStatus, PaymentStatus.Cancelled), ct);

            if (rows == 0) { await tx.RollbackAsync(ct); return false; }

            var items = await _context.OrderItems.Where(i => i.OrderId == orderId)
                .Select(i => new { i.ProductId, i.VariantId, i.Quantity }).ToListAsync(ct);

            foreach (var i in items)
            {
                int q = i.Quantity;
                if (i.VariantId is int vid)
                    await _context.ProductVariants.Where(v => v.Id == vid)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.Stock, v => v.Stock + q), ct);
                else
                    await _context.Products.Where(p => p.Id == i.ProductId)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + q), ct);
            }

            await _context.Payments.Where(p => p.OrderId == orderId && p.Status != PaymentStatus.Paid)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.Status, PaymentStatus.Cancelled), ct);

            await tx.CommitAsync(ct);
            return true;
        }

        private static string Truncate(string s, int max) => s.Length <= max ? s : s[..max];
    }

    // Every few minutes: cancels online orders that were never paid, so reserved stock comes back.
    public class PendingPaymentCleanupService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopes;
        private readonly RazorpaySettings _settings;
        private readonly ILogger<PendingPaymentCleanupService> _log;

        public PendingPaymentCleanupService(IServiceScopeFactory scopes, IOptions<RazorpaySettings> settings, ILogger<PendingPaymentCleanupService> log)
        {
            _scopes = scopes;
            _settings = settings.Value;
            _log = log;
        }

        protected override async Task ExecuteAsync(CancellationToken stopping)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(5));
            do
            {
                try
                {
                    using var scope = _scopes.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                    var payments = scope.ServiceProvider.GetRequiredService<OrderPaymentService>();

                    var cutoff = DateTime.UtcNow.AddMinutes(-Math.Max(5, _settings.PendingPaymentMinutes));
                    var ids = await db.Orders
                        .Where(o => o.PaymentMethod == PaymentMethod.Razorpay && o.Status == OrderStatus.Pending
                                    && o.PaymentStatus != PaymentStatus.Paid && o.OrderDate < cutoff)
                        .Select(o => o.Id).ToListAsync(stopping);

                    foreach (var id in ids)
                        if (await payments.CancelUnpaidAsync(id, stopping))
                            _log.LogInformation("Cancelled unpaid online order {OrderId} and returned its stock.", id);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    _log.LogError(ex, "Pending payment cleanup failed.");
                }
            }
            while (await timer.WaitForNextTickAsync(stopping));
        }
    }
}