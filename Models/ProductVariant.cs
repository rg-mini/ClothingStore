using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models
{
    public class ProductVariant
    {
        public int Id { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        // Source of truth going forward. Null means "this product has no size / no color option".
        public int? SizeId { get; set; }
        public SizeMaster? SizeMaster { get; set; }

        public int? ColorId { get; set; }
        public ColorMaster? ColorMaster { get; set; }

        // Existing text columns, kept as a display snapshot (copied from the master name on save).
        // Cart, orders and Color Special still read these, so they keep working unchanged.
        public string Size { get; set; } = string.Empty;
        public string Color { get; set; } = string.Empty;

        // New and optional. Unique when filled in.
        [StringLength(50)]
        public string? Sku { get; set; }

        public int Stock { get; set; }
    }
}