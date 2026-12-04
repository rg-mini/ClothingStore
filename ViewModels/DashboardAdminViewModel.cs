using ClothingStore.Models.Dashboard;

namespace ClothingStore.ViewModels
{
    public class DashboardAdminViewModel
    {
        public int SettingsId { get; set; }
        public DashboardTemplate ActiveTemplate { get; set; }
        public string ColorSpecialColor { get; set; } = "Black";
        public string? ColorSpecialText { get; set; }
        public bool ShowNewArrivals { get; set; }
        public bool ShowBestSellers { get; set; }
        public bool ShowRecommendations { get; set; }
        public bool ShowPromotion { get; set; }

        public List<Banner> Banners { get; set; } = new();
        public List<GenderSection> GenderSections { get; set; } = new();
        public List<CategoryShowcaseItem> CategoryShowcaseItems { get; set; } = new();
        public List<CategoryOption> AllCategories { get; set; } = new();
        public string? PromotionImageUrl { get; set; }
        public string? PromotionTitle { get; set; }
        public string? PromotionText { get; set; }
        public string? PromotionButtonText { get; set; }
        public string? PromotionLinkUrl { get; set; }
        public string? LogoUrl { get; set; }
    }
}