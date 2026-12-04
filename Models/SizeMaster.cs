using System.ComponentModel.DataAnnotations;

namespace ClothingStore.Models
{
    // Reusable list of sizes (XS, S, M ...). Variants point to these instead of free text.
    public class SizeMaster
    {
        public int Id { get; set; }

        [Required, StringLength(20)]
        public string Name { get; set; } = string.Empty;

        // Controls sort order (XS before S before M ...). Lower numbers come first.
        [Range(0, 1000)]
        public int DisplayOrder { get; set; }

        // Inactive sizes can't be chosen for NEW variants; existing variants keep working.
        public bool IsActive { get; set; } = true;
    }
}