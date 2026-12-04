namespace ClothingStore.ViewModels
{
    public class PayViewModel
    {
        public int OrderId { get; set; }
        public string KeyId { get; set; } = string.Empty;
        public string RazorpayOrderId { get; set; } = string.Empty;
        public long AmountPaise { get; set; }
        public string Currency { get; set; } = "INR";
        public string AmountDisplay { get; set; } = string.Empty;
        public string StoreName { get; set; } = "ClothingStore";
        public string? CustomerName { get; set; }
        public string? CustomerEmail { get; set; }
        public string? CustomerPhone { get; set; }
        public bool IsTest { get; set; }
    }
}