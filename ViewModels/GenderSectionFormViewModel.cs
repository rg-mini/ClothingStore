using System.ComponentModel.DataAnnotations;
using ClothingStore.Models.Dashboard;
using Microsoft.AspNetCore.Http;

namespace ClothingStore.ViewModels
{
    public class GenderSectionFormViewModel
    {
        public int Id { get; set; }
        public GenderSectionType Gender { get; set; }

        [Required, StringLength(50)]
        public string Title { get; set; } = string.Empty;

        public int? CategoryId { get; set; }
        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;

        public IFormFile? ImageFile { get; set; }
        public string? ExistingImageUrl { get; set; }

        public List<CategoryOption> Categories { get; set; } = new();
    }
}