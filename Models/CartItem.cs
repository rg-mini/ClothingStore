namespace ClothingStore.Models
{
    // Kept simple: tied to a user's session/account, not a full separate Cart entity.
    public class CartItem
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public string? Size { get; set; }
        public string? Color { get; set; }
        public int Quantity { get; set; }
        public int? VariantId { get; set; }
        public ProductVariant? Variant { get; set; }
    }
}