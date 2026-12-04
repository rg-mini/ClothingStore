using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models
{
    public class ColorMaster
    {
        public int Id { get; set; }

        [Required, StringLength(30)]
        public string Name { get; set; } = string.Empty;

        // "#RRGGBB". Strict pattern because this value is used inside a CSS style attribute.
        [StringLength(7)]
        [RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Use a hex color like #1A2B3C.")]
        public string? HexCode { get; set; }

        public bool IsActive { get; set; } = true;
    }
}