using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models.Dashboard
{
    public enum DashboardTemplate { Elegant, Minimalist, Playful }

    public class DashboardSettings
    {
        public int Id { get; set; }

        public DashboardTemplate ActiveTemplate { get; set; } = DashboardTemplate.Elegant;

        // Color Special section
        [StringLength(30)]
        public string ColorSpecialColor { get; set; } = "Black";

        // Optional admin override; falls back to a default sentence per color if blank
        [StringLength(200)]
        public string? ColorSpecialText { get; set; }

        // Optional section toggles
        public bool ShowNewArrivals { get; set; } = true;
        public bool ShowBestSellers { get; set; } = false;
        public bool ShowRecommendations { get; set; } = false;
        public bool ShowPromotion { get; set; } = false;
        // Promotional section content
        public string? PromotionImageUrl { get; set; }

        [StringLength(100)]
        public string? PromotionTitle { get; set; }

        [StringLength(200)]
        public string? PromotionText { get; set; }

        [StringLength(50)]
        public string? PromotionButtonText { get; set; }

        [StringLength(300)]
        public string? PromotionLinkUrl { get; set; }
        [StringLength(300)]
        public string? LogoUrl { get; set; }

    }
}