using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace ClothingStore.ViewModels
{
    public class BannerFormViewModel
    {
        public int Id { get; set; }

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

        public IFormFile? ImageFile { get; set; }
        public string? ExistingImageUrl { get; set; }
    }
}