namespace ClothingStore.ViewModels
{
    public class ManageVariantsViewModel
    {
        public int ProductId { get; set; }

        // Display only; rebuilt on every request.
        public string? ProductName { get; set; }
        public string? ProductSku { get; set; }
        public int ProductStockQuantity { get; set; }
        public List<SizeChoiceViewModel> Sizes { get; set; } = new();
        public List<ColorChoiceViewModel> Colors { get; set; } = new();

        // Posted back from the form.
        public bool ConfirmDiscard { get; set; }
        public List<VariantRowViewModel> Rows { get; set; } = new();
    }

    public class VariantRowViewModel
    {
        public int Id { get; set; }          // 0 = new, not saved yet
        public int? SizeId { get; set; }
        public int? ColorId { get; set; }
        public string SizeName { get; set; } = string.Empty;   // display only
        public string ColorName { get; set; } = string.Empty;  // display only
        public string? Sku { get; set; }
        public int Stock { get; set; }
        public bool Remove { get; set; }
    }

    public class SizeChoiceViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public bool Selected { get; set; }
    }

    public class ColorChoiceViewModel
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? HexCode { get; set; }   // only set when it is a valid #RRGGBB
        public bool IsActive { get; set; }
        public bool Selected { get; set; }
    }
}