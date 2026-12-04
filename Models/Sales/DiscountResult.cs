namespace ClothingStore.Models.Sales
{
    public class DiscountResult
    {
        public decimal OriginalPrice { get; set; }
        public decimal DiscountPercentage { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal FinalPrice { get; set; }
        public bool IsOnSale => DiscountPercentage > 0;
        public string? CampaignName { get; set; }
    }
}