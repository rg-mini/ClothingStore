using System.ComponentModel.DataAnnotations;
using ClothingStore.Models.Sales;

namespace ClothingStore.ViewModels
{
    public class SaleCampaignViewModel
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Required]
        [Range(0, 100)]
        [Display(Name = "Discount Percentage")]
        public decimal DiscountPercentage { get; set; }

        [Required]
        [Display(Name = "Start Date")]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; } = DateTime.Today;

        [Required]
        [Display(Name = "End Date")]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; } = DateTime.Today.AddDays(7);

        public bool IsActive { get; set; } = true;

        [Required]
        [Display(Name = "Apply To")]
        public ApplyToType ApplyToType { get; set; }

        [Display(Name = "Category")]
        public int? CategoryId { get; set; }

        [Display(Name = "Selected Products")]
        public List<int> SelectedProductIds { get; set; } = new();

        public List<CategoryOption> Categories { get; set; } = new();

    }

    public class ProductOption
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }
}