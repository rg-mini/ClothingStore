using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClothingStore.Models.Sales
{
    public enum CampaignStatus { Scheduled, Active, Expired, Inactive }

    public class SaleCampaign
    {
        public int Id { get; set; }

        [Required, StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(500)]
        public string? Description { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        [Range(0, 100)]
        public decimal DiscountPercentage { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        // Manual admin on/off switch — independent of date-derived status.
        // A campaign can be date-Active but still Inactive if the admin turns it off.
        public bool IsActive { get; set; } = true;

        public ApplyToType ApplyToType { get; set; }

        // Only used when ApplyToType == Category
        public int? CategoryId { get; set; }
        public Category? Category { get; set; }

        public ICollection<SaleCampaignProduct> SelectedProducts { get; set; } = new List<SaleCampaignProduct>();

        [NotMapped]
        public CampaignStatus Status
        {
            get
            {
                if (!IsActive) return CampaignStatus.Inactive;
                var now = DateTime.UtcNow;
                if (now < StartDate) return CampaignStatus.Scheduled;
                if (now > EndDate) return CampaignStatus.Expired;
                return CampaignStatus.Active;
            }
        }
    }
}