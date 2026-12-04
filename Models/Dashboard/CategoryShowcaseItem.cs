namespace ClothingStore.Models.Dashboard
{
    public class CategoryShowcaseItem
    {
        public int Id { get; set; }

        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // Optional override image for the showcase tile; falls back to a default look if blank
        public string? ImageUrl { get; set; }

        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}