using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models.Dashboard
{
    public enum GenderSectionType { ForHim, ForHer }

    public class GenderSection
    {
        public int Id { get; set; }

        public GenderSectionType Gender { get; set; }

        [Required]
        public string ImageUrl { get; set; } = string.Empty;

        [Required, StringLength(50)]
        public string Title { get; set; } = string.Empty;

        // Links to an existing Category — reuses your current category/product filtering
        public int? CategoryId { get; set; }
        public Category? Category { get; set; }

        public int DisplayOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }
}