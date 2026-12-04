namespace ClothingStore.Models.Sales
{
    // Mapping table — only populated when a campaign's ApplyToType is SelectedProducts.
    public class SaleCampaignProduct
    {
        public int Id { get; set; }

        public int SaleCampaignId { get; set; }
        public SaleCampaign? SaleCampaign { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }
    }
}