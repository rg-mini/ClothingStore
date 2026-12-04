using ClothingStore.Models;

namespace ClothingStore.Services
{
    // The one place that decides whether a cart line can be bought. Used by the cart page and by checkout.
    // Expects item.Product with its Variants loaded.
    public static class CartRules
    {
        public static ProductVariant? FindVariant(CartItem item)
            => item.VariantId is int id ? item.Product?.Variants.FirstOrDefault(v => v.Id == id) : null;

        public static int AvailableStock(CartItem item)
        {
            var product = item.Product;
            if (product is null || !product.IsActive) return 0;
            if (product.Variants.Any()) return FindVariant(item)?.Stock ?? 0;
            return item.VariantId is null ? product.StockQuantity : 0;
        }

        // Returns null when the line can be bought, otherwise a short reason to show the customer.
        public static string? GetProblem(CartItem item, int quantity)
        {
            var product = item.Product;
            if (product is null || !product.IsActive) return "This product is no longer available.";

            if (product.Variants.Any())
            {
                if (item.VariantId is null) return "This item needs a size/color. Remove it and add it again.";
                var variant = FindVariant(item);
                if (variant is null) return "This size/color is no longer available.";
                if (variant.Stock <= 0) return "Out of stock.";
                if (quantity > variant.Stock) return $"Only {variant.Stock} left.";
                return null;
            }

            if (item.VariantId is not null) return "This option is no longer available.";
            if (product.StockQuantity <= 0) return "Out of stock.";
            if (quantity > product.StockQuantity) return $"Only {product.StockQuantity} left.";
            return null;
        }
    }
}