using ClothingStore.Models;
using ClothingStore.Models.Sales;

namespace ClothingStore.Services
{
    public interface IPricingService
    {
        // activeCampaigns should already be filtered to CampaignStatus.Active by the caller
        // (typically fetched once per request and reused across many products).
        DiscountResult GetPricing(Product product, List<SaleCampaign> activeCampaigns);
    }

    public class PricingService : IPricingService
    {
        // Priority rule (documented, no stacking):
        // 1. A campaign specifically targeting this product (SelectedProducts)
        // 2. A campaign targeting this product's Category
        // 3. A campaign targeting AllProducts
        // Ties within the same priority level are broken by the highest discount percentage.
        public DiscountResult GetPricing(Product product, List<SaleCampaign> activeCampaigns)
        {
            var applicable = activeCampaigns.Where(c => AppliesTo(c, product)).ToList();

            SaleCampaign? winner = null;

            var selectedProductMatches = applicable.Where(c => c.ApplyToType == ApplyToType.SelectedProducts).ToList();
            if (selectedProductMatches.Any())
            {
                winner = selectedProductMatches.OrderByDescending(c => c.DiscountPercentage).First();
            }
            else
            {
                var categoryMatches = applicable.Where(c => c.ApplyToType == ApplyToType.Category).ToList();
                if (categoryMatches.Any())
                {
                    winner = categoryMatches.OrderByDescending(c => c.DiscountPercentage).First();
                }
                else
                {
                    var allProductMatches = applicable.Where(c => c.ApplyToType == ApplyToType.AllProducts).ToList();
                    if (allProductMatches.Any())
                    {
                        winner = allProductMatches.OrderByDescending(c => c.DiscountPercentage).First();
                    }
                }
            }

            if (winner is null)
            {
                return new DiscountResult
                {
                    OriginalPrice = product.Price,
                    DiscountPercentage = 0,
                    DiscountAmount = 0,
                    FinalPrice = product.Price
                };
            }

            decimal discountAmount = Math.Round(product.Price * winner.DiscountPercentage / 100m, 2);
            decimal finalPrice = product.Price - discountAmount;

            return new DiscountResult
            {
                OriginalPrice = product.Price,
                DiscountPercentage = winner.DiscountPercentage,
                DiscountAmount = discountAmount,
                FinalPrice = finalPrice,
                CampaignName = winner.Name
            };
        }

        private static bool AppliesTo(SaleCampaign campaign, Product product)
        {
            return campaign.ApplyToType switch
            {
                ApplyToType.AllProducts => true,
                ApplyToType.Category => campaign.CategoryId == product.CategoryId,
                ApplyToType.SelectedProducts => campaign.SelectedProducts.Any(sp => sp.ProductId == product.Id),
                _ => false
            };
        }
    }
}