using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models
{
    public enum PaymentMethod { CashOnDelivery = 1, Razorpay = 2 }
    public enum PaymentStatus { Pending = 1, Paid = 2, Failed = 3, Cancelled = 4 }

    // One row per ONLINE order. COD orders have no Payment row.
    public class Payment
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        public decimal Amount { get; set; }

        [StringLength(3)]
        public string Currency { get; set; } = "INR";

        [Required, StringLength(100)]
        public string RazorpayOrderId { get; set; } = string.Empty;

        [StringLength(100)]
        public string? RazorpayPaymentId { get; set; }

        [StringLength(30)]
        public string? Instrument { get; set; }          // upi, card, netbanking, wallet

        [StringLength(300)]
        public string? FailureReason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? PaidAt { get; set; }
    }
}