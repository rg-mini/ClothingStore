using ClothingStore.Models;
using ClothingStore.Models.Dashboard;

namespace ClothingStore.ViewModels
{
    public class CustomerDashboardViewModel
    {
        public DashboardTemplate ActiveTemplate { get; set; }

        public List<Banner> Banners { get; set; } = new();
        public List<GenderSection> GenderSections { get; set; } = new();
        public List<CategoryShowcaseItem> CategoryShowcaseItems { get; set; } = new();

        // Color Special (foundation only for now — full editorial layout comes in a later stage)
        public string ColorSpecialColor { get; set; } = "Black";
        public string ColorSpecialText { get; set; } = string.Empty;
        public List<Product> ColorSpecialProducts { get; set; } = new();

        public bool ShowNewArrivals { get; set; }
        public List<Product> NewArrivals { get; set; } = new();
        public bool ColorSpecialIsDark { get; set; }
        public bool ShowBestSellers { get; set; }
        public List<Product> BestSellers { get; set; } = new();

        public bool ShowRecommendations { get; set; }
        public List<Product> Recommendations { get; set; } = new();

        public bool ShowPromotion { get; set; }
        public string? PromotionImageUrl { get; set; }
        public string? PromotionTitle { get; set; }
        public string? PromotionText { get; set; }
        public string? PromotionButtonText { get; set; }
        public string? PromotionLinkUrl { get; set; }
        public List<Product> FeaturedProducts { get; set; } = new();

        public HashSet<int> UnavailableProductIds { get; set; } = new();
        public string ImageStateClass(int productId) => UnavailableProductIds.Contains(productId) ? "img-unavailable" : "";
    }
}