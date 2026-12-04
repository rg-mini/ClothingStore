using System.Linq.Expressions;
using ClothingStore.Models;

namespace ClothingStore.Services
{
    // One rule for "can this product be bought?", usable both in database queries and in memory.
    public static class ProductAvailability
    {
        public static readonly Expression<Func<Product, bool>> IsAvailableExpr = p =>
            p.IsActive &&
            (p.Variants.Any(v => v.Stock > 0) || (!p.Variants.Any() && p.StockQuantity > 0));

        private static readonly Func<Product, bool> Compiled = IsAvailableExpr.Compile();

        // In memory: the product's Variants must already be loaded (Include). If they aren't,
        // a product with variants would be judged by its product-level StockQuantity instead.
        public static bool IsAvailable(Product product) => Compiled(product);
    }
}