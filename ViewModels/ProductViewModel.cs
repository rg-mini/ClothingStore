using System.ComponentModel.DataAnnotations;
using ClothingStore.Models;
using Microsoft.AspNetCore.Http;

namespace ClothingStore.ViewModels
{
    public class ProductViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(150)]
        [Display(Name = "Product Name")]
        public string Name { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Required]
        [Range(0.01, 100000)]
        public decimal Price { get; set; }

        [Required, StringLength(50)]
        public string SKU { get; set; } = string.Empty;

        [Required]
        [Range(0, 100000)]
        [Display(Name = "Stock Quantity")]
        public int StockQuantity { get; set; }

        [Display(Name = "Active (visible to customers)")]
        public bool IsActive { get; set; } = true;

        [Required]
        [Display(Name = "Category")]
        public int CategoryId { get; set; }

        [Required(ErrorMessage = "Please choose a target audience.")]
        [EnumDataType(typeof(TargetAudience))]
        [Display(Name = "Target Audience")]
        public TargetAudience? TargetAudience { get; set; }

        public List<CategoryOption> Categories { get; set; } = new();

        [Display(Name = "Featured Product")]
        public bool IsFeatured { get; set; }

        // ----- Pictures -----
        // New uploads (several allowed).
        public List<IFormFile> ImageFiles { get; set; } = new();

        // Edit only: pictures already saved (display only, rebuilt from the database each time).
        public List<ProductImageViewModel> ExistingImages { get; set; } = new();

        // Edit only: which existing picture is the main one, and which to remove.
        public int? PrimaryImageId { get; set; }
        public List<int> RemoveImageIds { get; set; } = new();

        [Display(Name = "Fabric")]
        public int? FabricId { get; set; }
        [Display(Name = "Pattern")]
        public int? PatternId { get; set; }
        [Display(Name = "Fit")]
        public int? FitId { get; set; }

        [Display(Name = "Style")]
        public int? StyleId { get; set; }
    }

    public class ProductImageViewModel
    {
        public int Id { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public bool IsPrimary { get; set; }
    }

    public class CategoryOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}