namespace ClothingStore.ViewModels
{
    public class EmptyStateViewModel
    {
        public string Icon { get; set; } = "bi-inbox";
        public string Title { get; set; } = string.Empty;
        public string? Message { get; set; }
        public string? ButtonText { get; set; }
        public string? ButtonUrl { get; set; }
    }
}