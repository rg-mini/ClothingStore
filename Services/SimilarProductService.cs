using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Services
{
    public record SimilarResult(Product Source, IReadOnlyList<Product> Items);

    public interface ISimilarProductService
    {
        // Returns null when the product does not exist.
        Task<SimilarResult?> GetSimilarAsync(int productId, int count = 6, CancellationToken cancellationToken = default);
    }

    // Plug-in point for future signals (visual image similarity, personalization ...).
    // Register an implementation with AddScoped<IExtraSimilaritySignal, YourSignal>() and it is used automatically.
    public interface IExtraSimilaritySignal
    {
        double Weight { get; }
        // Score from 0 to 1 per candidate product id. Missing ids count as 0.
        Task<IReadOnlyDictionary<int, double>> ScoreAsync(int sourceProductId, IReadOnlyCollection<int> candidateIds, CancellationToken cancellationToken);
    }

    // ===== Every tuning value lives here =====
    public static class SimilarityWeights
    {
        public const double Category = 20;
        public const double Audience = 30;
        public const double Color = 15;
        public const double Price = 15;
        public const double Pattern = 8;
        public const double Fabric = 6;
        public const double Fit = 4;
        public const double Style = 2;

        public const double RelatedCategoryFactor = 0.6;   // parent, child or sibling category
        public const double UnisexAudienceFactor = 0.5;    // one side is Unisex
        public const double KidsAudienceFactor = 0.3;      // Boys vs Girls
        public const double ColorFamilyFactor = 0.6;       // same family, different shade
        public const double PriceZeroAtDifference = 0.5;   // 50% price difference scores 0

        public const double MinPercent = 40;               // below this: only used as fallback
        public const int MaxCandidates = 300;
    }

    public class SimilarProductService : ISimilarProductService
    {
        private readonly ApplicationDbContext _context;
        private readonly IEnumerable<IExtraSimilaritySignal> _extraSignals;

        public SimilarProductService(ApplicationDbContext context, IEnumerable<IExtraSimilaritySignal> extraSignals)
        {
            _context = context;
            _extraSignals = extraSignals;
        }

        private sealed class Candidate
        {
            public int Id { get; set; }
            public int CategoryId { get; set; }
            public TargetAudience Audience { get; set; }
            public decimal Price { get; set; }
            public int? FabricId { get; set; }
            public int? PatternId { get; set; }
            public int? FitId { get; set; }
            public int? StyleId { get; set; }
            public bool Available { get; set; }
            public DateTime CreatedAt { get; set; }
            public List<int> ColorIds { get; set; } = new();
            public double Percent { get; set; }
        }

        public async Task<SimilarResult?> GetSimilarAsync(int productId, int count = 6, CancellationToken ct = default)
        {
            count = Math.Clamp(count, 1, 12);

            // The source may be inactive (for example on the Wishlist); it is simply never returned.
            var source = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId, ct);
            if (source is null) return null;

            var sourceColorIds = await _context.ProductVariants.AsNoTracking()
                .Where(v => v.ProductId == productId && v.ColorId != null)
                .Select(v => v.ColorId!.Value).Distinct().ToListAsync(ct);

            // Small tables, loaded once: category tree and color families.
            var parentOf = await _context.Categories.AsNoTracking()
                .Select(c => new { c.Id, c.ParentCategoryId })
                .ToDictionaryAsync(c => c.Id, c => c.ParentCategoryId, ct);
            var related = RelatedCategoryIds(source.CategoryId, parentOf);

            var colorFamilies = (await _context.ColorMasters.AsNoTracking()
                .Select(c => new { c.Id, c.Name, c.HexCode }).ToListAsync(ct))
                .ToDictionary(c => c.Id, c => ColorFamily(c.Name, c.HexCode));

            // ----- 1. The database picks a bounded, light candidate list -----
            var audiences = source.TargetAudience == TargetAudience.Unisex
                ? Enum.GetValues<TargetAudience>().ToList()
                : new List<TargetAudience> { source.TargetAudience, TargetAudience.Unisex };

            var candidates = await _context.Products.AsNoTracking()
                .Where(p => p.IsActive && p.Id != productId)
                .Where(p => audiences.Contains(p.TargetAudience))
                .OrderByDescending(p => p.TargetAudience == source.TargetAudience)
                .ThenByDescending(p => related.Contains(p.CategoryId))
                .ThenByDescending(p => p.CreatedAt)
                .Take(SimilarityWeights.MaxCandidates)
                .Select(p => new Candidate
                {
                    Id = p.Id,
                    CategoryId = p.CategoryId,
                    Audience = p.TargetAudience,
                    Price = p.Price,
                    FabricId = p.FabricId,
                    PatternId = p.PatternId,
                    FitId = p.FitId,
                    StyleId = p.StyleId,
                    CreatedAt = p.CreatedAt,
                    Available = p.Variants.Any(v => v.Stock > 0) || (!p.Variants.Any() && p.StockQuantity > 0),
                    ColorIds = p.Variants.Where(v => v.ColorId != null).Select(v => v.ColorId!.Value).Distinct().ToList()
                })
                .ToListAsync(ct);

            // ----- 2. Score them in memory (at most 300 small rows) -----
            double possible = SimilarityWeights.Category + SimilarityWeights.Audience + SimilarityWeights.Price;
            if (sourceColorIds.Count > 0) possible += SimilarityWeights.Color;
            if (source.PatternId != null) possible += SimilarityWeights.Pattern;
            if (source.FabricId != null) possible += SimilarityWeights.Fabric;
            if (source.FitId != null) possible += SimilarityWeights.Fit;
            if (source.StyleId != null) possible += SimilarityWeights.Style;

            var extraScores = new List<(double Weight, IReadOnlyDictionary<int, double> Scores)>();
            var candidateIds = candidates.Select(c => c.Id).ToList();
            foreach (var signal in _extraSignals)
            {
                extraScores.Add((signal.Weight, await signal.ScoreAsync(productId, candidateIds, ct)));
                possible += signal.Weight;
            }

            foreach (var c in candidates)
            {
                double earned = SimilarityWeights.Category * CategoryScore(source.CategoryId, c.CategoryId, related)
                              + SimilarityWeights.Audience * AudienceScore(source.TargetAudience, c.Audience)
                              + SimilarityWeights.Price * PriceScore(source.Price, c.Price);

                if (sourceColorIds.Count > 0) earned += SimilarityWeights.Color * ColorScore(sourceColorIds, c.ColorIds, colorFamilies);
                if (source.PatternId != null && c.PatternId == source.PatternId) earned += SimilarityWeights.Pattern;
                if (source.FabricId != null && c.FabricId == source.FabricId) earned += SimilarityWeights.Fabric;
                if (source.FitId != null && c.FitId == source.FitId) earned += SimilarityWeights.Fit;
                if (source.StyleId != null && c.StyleId == source.StyleId) earned += SimilarityWeights.Style;

                foreach (var (weight, scores) in extraScores)
                    if (scores.TryGetValue(c.Id, out var s)) earned += weight * Math.Clamp(s, 0, 1);

                c.Percent = possible <= 0 ? 0 : earned / possible * 100;
            }

            // ----- 3. Pick: good matches first, then relaxed fallback, then newest compatible -----
            IOrderedEnumerable<Candidate> Ranked(IEnumerable<Candidate> list) =>
                list.OrderByDescending(c => c.Available).ThenByDescending(c => c.Percent).ThenByDescending(c => c.CreatedAt);

            var chosen = Ranked(candidates.Where(c => c.Percent >= SimilarityWeights.MinPercent)).Take(count).Select(c => c.Id).ToList();

            if (chosen.Count < count)
                chosen.AddRange(Ranked(candidates.Where(c => c.Percent > 0 && !chosen.Contains(c.Id)))
                    .Take(count - chosen.Count).Select(c => c.Id));

            if (chosen.Count < count)
            {
                var taken = chosen.ToList();
                var filler = await _context.Products.AsNoTracking()
                    .Where(p => p.IsActive && p.Id != productId && !taken.Contains(p.Id) && audiences.Contains(p.TargetAudience))
                    .Where(p => p.Variants.Any(v => v.Stock > 0) || (!p.Variants.Any() && p.StockQuantity > 0))
                    .OrderByDescending(p => p.CreatedAt)
                    .Take(count - chosen.Count)
                    .Select(p => p.Id).ToListAsync(ct);
                chosen.AddRange(filler);
            }

            if (chosen.Count == 0) return new SimilarResult(source, Array.Empty<Product>());

            // ----- 4. Load only the winners, with everything the product card needs -----
            var products = await _context.Products.AsNoTracking()
                .Include(p => p.Category)
                .Include(p => p.Variants).ThenInclude(v => v.SizeMaster)
                .Include(p => p.Variants).ThenInclude(v => v.ColorMaster)
                .Include(p => p.Images)
                .AsSplitQuery()
                .Where(p => chosen.Contains(p.Id))
                .ToListAsync(ct);

            var ordered = chosen.Select(id => products.FirstOrDefault(p => p.Id == id)).Where(p => p != null).Select(p => p!).ToList();
            return new SimilarResult(source, ordered);
        }

        // ===== Signals (each returns 0 to 1) =====

        private static HashSet<int> RelatedCategoryIds(int id, Dictionary<int, int?> parentOf)
        {
            var set = new HashSet<int> { id };
            parentOf.TryGetValue(id, out var parent);
            if (parent.HasValue) set.Add(parent.Value);
            foreach (var kv in parentOf)
            {
                if (kv.Value == id) set.Add(kv.Key);                           // child
                if (parent.HasValue && kv.Value == parent) set.Add(kv.Key);    // sibling
            }
            return set;
        }

        private static double CategoryScore(int sourceId, int candidateId, HashSet<int> related) =>
            candidateId == sourceId ? 1 : related.Contains(candidateId) ? SimilarityWeights.RelatedCategoryFactor : 0;

        private static double AudienceScore(TargetAudience a, TargetAudience b)
        {
            if (a == b) return 1;
            if (a == TargetAudience.Unisex || b == TargetAudience.Unisex) return SimilarityWeights.UnisexAudienceFactor;
            bool kids = (a == TargetAudience.Boys || a == TargetAudience.Girls) && (b == TargetAudience.Boys || b == TargetAudience.Girls);
            return kids ? SimilarityWeights.KidsAudienceFactor : 0;
        }

        private static double PriceScore(decimal source, decimal candidate)
        {
            if (source <= 0) return 0;
            double diff = (double)(Math.Abs(candidate - source) / source);
            return Math.Max(0, 1 - diff / SimilarityWeights.PriceZeroAtDifference);
        }

        private static double ColorScore(List<int> source, List<int> candidate, Dictionary<int, string> families)
        {
            if (candidate.Count == 0) return 0;
            double sum = 0;
            foreach (var s in source)
            {
                double best = 0;
                foreach (var c in candidate)
                {
                    if (c == s) { best = 1; break; }
                    if (families.TryGetValue(s, out var fs) && families.TryGetValue(c, out var fc) && fs == fc)
                        best = Math.Max(best, SimilarityWeights.ColorFamilyFactor);
                }
                sum += best;
            }
            return sum / source.Count;
        }

        // ===== Color families: "Navy", "Royal Blue" and "Sky Blue" all become "blue" =====

        private static readonly (string Key, string Family)[] NameFamilies =
        {
            ("navy","blue"), ("blue","blue"), ("cyan","blue"), ("denim","blue"),
            ("teal","green"), ("green","green"), ("olive","green"), ("mint","green"), ("lime","green"),
            ("red","red"), ("maroon","red"), ("burgundy","red"), ("wine","red"), ("crimson","red"),
            ("pink","pink"), ("rose","pink"), ("magenta","pink"),
            ("orange","orange"), ("coral","orange"), ("peach","orange"),
            ("yellow","yellow"), ("mustard","yellow"), ("gold","yellow"),
            ("purple","purple"), ("violet","purple"), ("lavender","purple"), ("plum","purple"),
            ("brown","brown"), ("chocolate","brown"), ("coffee","brown"),
            ("beige","beige"), ("cream","beige"), ("khaki","beige"), ("ivory","beige"),
            ("black","black"), ("white","white"),
            ("grey","grey"), ("gray","grey"), ("silver","grey"), ("charcoal","grey")
        };

        private static string ColorFamily(string name, string? hex)
        {
            var n = (name ?? string.Empty).ToLowerInvariant();
            foreach (var (key, family) in NameFamilies)
                if (n.Contains(key)) return family;

            if (hex is { Length: 7 } && hex[0] == '#'
                && int.TryParse(hex.AsSpan(1, 2), System.Globalization.NumberStyles.HexNumber, null, out var r)
                && int.TryParse(hex.AsSpan(3, 2), System.Globalization.NumberStyles.HexNumber, null, out var g)
                && int.TryParse(hex.AsSpan(5, 2), System.Globalization.NumberStyles.HexNumber, null, out var b))
            {
                double rf = r / 255.0, gf = g / 255.0, bf = b / 255.0;
                double max = Math.Max(rf, Math.Max(gf, bf)), min = Math.Min(rf, Math.Min(gf, bf));
                double l = (max + min) / 2, d = max - min;
                double s = d == 0 ? 0 : d / (1 - Math.Abs(2 * l - 1));

                if (l < 0.15) return "black";
                if (l > 0.92 && s < 0.25) return "white";
                if (s < 0.12) return "grey";

                double h = max == rf ? 60 * (((gf - bf) / d) % 6)
                         : max == gf ? 60 * ((bf - rf) / d + 2)
                         : 60 * ((rf - gf) / d + 4);
                if (h < 0) h += 360;

                if (h < 15 || h >= 345) return "red";
                if (h < 45) return l < 0.35 ? "brown" : "orange";
                if (h < 70) return "yellow";
                if (h < 165) return "green";
                if (h < 255) return "blue";
                if (h < 290) return "purple";
                return "pink";
            }

            return n.Length > 0 ? n : "unknown";   // unknown colors only match themselves
        }
    }
}