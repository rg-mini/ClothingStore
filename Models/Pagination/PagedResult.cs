namespace ClothingStore.Models.Pagination
{
    public class PagedResult<T>
    {
        public List<T> Items { get; set; } = new();
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalCount { get; set; }
        public bool? HasMoreOverride { get; set; }
        public bool HasMore => HasMoreOverride ?? ((Page * PageSize) < TotalCount);
    }
}