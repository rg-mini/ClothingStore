namespace ClothingStore.Models
{
    // Kids is deliberately NOT a value: it's only a navigation grouping for Boys + Girls.
    // 0 is intentionally unused, so an unset value can never be mistaken for a real audience.
    public enum TargetAudience
    {
        Men = 1,
        Women = 2,
        Boys = 3,
        Girls = 4,
        Unisex = 5
    }
}