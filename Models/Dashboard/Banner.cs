using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models.Dashboard
{
    public class Banner
    {
        public int Id { get; set; }

        [Required]
        public string ImageUrl { get; set; } = string.Empty;

        [Required, StringLength(100)]
        public string Title { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Subtitle { get; set; }

        [StringLength(50)]
        public string? ButtonText { get; set; }

        [StringLength(300)]
        public string? LinkUrl { get; set; }

        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}