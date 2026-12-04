namespace ClothingStore.Services
{
    public static class ColorSpecialTextProvider
    {
        private static readonly Dictionary<string, string> Defaults = new(StringComparer.OrdinalIgnoreCase)
        {
            ["Black"] = "Timeless. Bold. Effortless.",
            ["Blue"] = "Cool tones. Endless possibilities.",
            ["White"] = "Clean lines. Quiet confidence.",
            ["Red"] = "Bold statements. Undeniable presence.",
            ["Green"] = "Fresh perspective. Grounded style.",
            ["Pink"] = "Soft edges. Modern charm."
        };

        // Dark backgrounds need light text, and vice versa.
        private static readonly HashSet<string> DarkColors = new(StringComparer.OrdinalIgnoreCase)
        {
            "Black", "Blue", "Green", "Red"
        };

        public static string GetText(string color, string? adminOverride)
        {
            if (!string.IsNullOrWhiteSpace(adminOverride)) return adminOverride;
            return Defaults.TryGetValue(color, out var text) ? text : $"Discover {color}.";
        }

        public static bool IsDarkBackground(string color) => DarkColors.Contains(color);
    }
}