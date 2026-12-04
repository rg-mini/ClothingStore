namespace ClothingStore.Models.Pagination
{
    public class PaginationOptions
    {
        public const string SectionName = "Pagination";

        public int DefaultPageSize { get; set; } = 10;
        public int MaxPageSize { get; set; } = 50;
    }
}