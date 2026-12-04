using Microsoft.AspNetCore.Identity;

namespace ClothingStore.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FullName { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? PostalCode { get; set; }

        public ICollection<Order> Orders { get; set; } = new List<Order>();
    }
}