namespace ClothingStore.Models
{
    public static class AudienceFilter
    {
        // The audience values a URL key stands for. "Kids" is a navigation grouping (Boys + Girls).
        // Returns null for empty or invalid keys, which means "no audience filter".
        public static List<TargetAudience>? Parse(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;

            if (key.Equals("Kids", StringComparison.OrdinalIgnoreCase))
                return new List<TargetAudience> { TargetAudience.Boys, TargetAudience.Girls };

            // Reject numeric input ("1", "99"): Enum.TryParse accepts numbers, we only want names.
            if (!int.TryParse(key, out _)
                && Enum.TryParse<TargetAudience>(key, ignoreCase: true, out var audience)
                && Enum.IsDefined(audience))
                return new List<TargetAudience> { audience };

            return null;
        }

        // Canonical key to carry in URLs and ViewBag, so garbage input never propagates.
        public static string? Normalize(string? key)
        {
            if (string.IsNullOrWhiteSpace(key)) return null;
            if (key.Equals("Kids", StringComparison.OrdinalIgnoreCase)) return "Kids";
            var parsed = Parse(key);
            return parsed is { Count: 1 } ? parsed[0].ToString() : null;
        }
    }
}