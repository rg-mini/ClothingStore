namespace ClothingStore.ViewModels
{
    public class InfiniteScrollViewModel
    {
        public string LoadMoreUrl { get; set; } = string.Empty;
        public bool HasMore { get; set; }
        public string ItemsHtml { get; set; } = string.Empty;
    }
}