using System.ComponentModel.DataAnnotations.Schema;

namespace ClothingStore.Models
{
    public class OrderItem
    {
        public int Id { get; set; }

        public int OrderId { get; set; }
        public Order? Order { get; set; }

        public int ProductId { get; set; }
        public Product? Product { get; set; }

        public string ProductName { get; set; } = string.Empty; // snapshot at time of order
        public string? Size { get; set; }
        public string? Color { get; set; }
        public int Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }
        public int? VariantId { get; set; }   // lets a cancelled order return stock to the right variant
    }
}