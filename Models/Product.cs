using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClothingStore.Models
{
    public class Product
    {
        public int Id { get; set; }

        [Required, StringLength(150)]
        public string Name { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        [Range(0, 100000)]
        public decimal Price { get; set; }

        [Required, StringLength(50)]
        public string SKU { get; set; } = string.Empty;

        public int StockQuantity { get; set; }

        public string? ImageUrl { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Foreign key
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
        public TargetAudience TargetAudience { get; set; } = TargetAudience.Unisex;
        public bool IsFeatured { get; set; } = false;
        public ICollection<ProductImage> Images { get; set; } = new List<ProductImage>();


        public int? PatternId { get; set; }
        public PatternMaster? Pattern { get; set; }

        public int? FabricId { get; set; }
        public FabricMaster? Fabric { get; set; }

        public int? FitId { get; set; }
        public FitMaster? Fit { get; set; }

        public int? StyleId { get; set; }
        public StyleMaster? Style { get; set; }
    }
}
