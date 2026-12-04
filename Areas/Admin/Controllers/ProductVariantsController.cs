using System.Text.RegularExpressions;
using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ProductVariantsController : Controller
    {
        private const int MaxRows = 300;
        private static readonly Regex HexPattern = new("^#[0-9A-Fa-f]{6}$");

        private readonly ApplicationDbContext _context;

        public ProductVariantsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/ProductVariants?productId=5
        public async Task<IActionResult> Index(int productId)
        {
            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId);
            if (product is null) return NotFound();

            var existing = await _context.ProductVariants.AsNoTracking()
                .Include(v => v.SizeMaster)
                .Include(v => v.ColorMaster)
                .Where(v => v.ProductId == productId)
                .ToListAsync();

            var vm = new ManageVariantsViewModel
            {
                ProductId = productId,
                Rows = existing
                    .OrderBy(v => v.SizeMaster?.DisplayOrder ?? int.MaxValue)
                    .ThenBy(v => v.SizeMaster?.Name)
                    .ThenBy(v => v.ColorMaster?.Name)
                    .Select(v => new VariantRowViewModel
                    {
                        Id = v.Id,
                        SizeId = v.SizeId,
                        ColorId = v.ColorId,
                        Sku = v.Sku,
                        Stock = v.Stock
                    })
                    .ToList()
            };

            await FillViewModelAsync(vm, product);
            return View(vm);
        }

        // POST: Admin/ProductVariants/Save
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Save(ManageVariantsViewModel vm)
        {
            var product = await _context.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == vm.ProductId);
            if (product is null) return NotFound();

            vm.Rows ??= new List<VariantRowViewModel>();

            if (vm.Rows.Count > MaxRows)
            {
                ModelState.AddModelError(string.Empty, $"Too many rows (maximum {MaxRows}).");
                return await RedisplayAsync(vm, product);
            }

            var existing = await _context.ProductVariants
                .Include(v => v.SizeMaster)
                .Include(v => v.ColorMaster)
                .Where(v => v.ProductId == vm.ProductId)
                .ToListAsync();
            var existingById = existing.ToDictionary(v => v.Id);

            var sizes = await _context.SizeMasters.AsNoTracking().ToDictionaryAsync(s => s.Id);
            var colors = await _context.ColorMasters.AsNoTracking().ToDictionaryAsync(c => c.Id);

            // Existing variants: size and color always come from the database, never from the form.
            foreach (var row in vm.Rows.Where(r => r.Id > 0))
            {
                if (existingById.TryGetValue(row.Id, out var dbVariant))
                {
                    row.SizeId = dbVariant.SizeId;
                    row.ColorId = dbVariant.ColorId;
                }
            }

            var errors = new List<string>();
            var seenIds = new HashSet<int>();
            var removals = new List<ProductVariant>();
            var updateRows = new Dictionary<int, VariantRowViewModel>();
            var additions = new List<VariantRowViewModel>();

            foreach (var row in vm.Rows)
            {
                row.Sku = string.IsNullOrWhiteSpace(row.Sku) ? null : row.Sku.Trim();

                if (row.Id > 0)
                {
                    if (!existingById.TryGetValue(row.Id, out var variant))
                    {
                        errors.Add("A variant on this page no longer exists. Reload the page and try again.");
                        continue;
                    }
                    if (!seenIds.Add(row.Id))
                    {
                        errors.Add("The same variant was submitted twice.");
                        continue;
                    }

                    if (row.Remove) removals.Add(variant);
                    else updateRows[row.Id] = row;
                }
                else
                {
                    if (row.Remove) continue;

                    if (!row.SizeId.HasValue && !row.ColorId.HasValue)
                    {
                        errors.Add("Each new variant needs a size or a color.");
                        continue;
                    }
                    if (row.SizeId.HasValue && (!sizes.TryGetValue(row.SizeId.Value, out var size) || !size.IsActive))
                    {
                        errors.Add("A selected size is missing or inactive.");
                        continue;
                    }
                    if (row.ColorId.HasValue && (!colors.TryGetValue(row.ColorId.Value, out var color) || !color.IsActive))
                    {
                        errors.Add("A selected color is missing or inactive.");
                        continue;
                    }

                    additions.Add(row);
                }
            }

            // Stock and SKU rules for every row we are keeping.
            foreach (var row in updateRows.Values.Concat(additions))
            {
                if (row.Stock < 0 || row.Stock > 100000)
                    errors.Add("Stock must be between 0 and 100000.");
                if (row.Sku != null && row.Sku.Length > 50)
                    errors.Add("A SKU can be at most 50 characters.");
            }

            // No duplicate combinations (also blocks re-adding a combination that is being removed in the same save).
            var takenCombos = existing.Select(v => (Size: v.SizeId, Color: v.ColorId)).ToHashSet();
            var newCombos = new HashSet<(int? Size, int? Color)>();
            foreach (var row in additions)
            {
                var combo = (Size: row.SizeId, Color: row.ColorId);
                if (takenCombos.Contains(combo) || !newCombos.Add(combo))
                    errors.Add($"The combination {Describe(row, sizes, colors)} already exists for this product.");
            }

            // Every variant of a product must be the same kind.
            var removedIds = removals.Select(v => v.Id).ToHashSet();
            var shapes = existing.Where(v => !removedIds.Contains(v.Id))
                .Select(v => (Size: v.SizeId.HasValue, Color: v.ColorId.HasValue))
                .Concat(additions.Select(r => (Size: r.SizeId.HasValue, Color: r.ColorId.HasValue)))
                .Distinct()
                .ToList();
            if (shapes.Count > 1)
                errors.Add("All variants of a product must be the same kind (size + color, size only, or color only). Tick Remove on the existing variants first if you want to change the kind.");

            // SKUs must be unique (case-insensitive, like the database index).
            var skus = new List<string>();
            foreach (var v in existing.Where(x => !removedIds.Contains(x.Id)))
            {
                string? sku = updateRows.TryGetValue(v.Id, out var ur) ? ur.Sku : v.Sku;
                if (sku != null) skus.Add(sku);
            }
            skus.AddRange(additions.Where(r => r.Sku != null).Select(r => r.Sku!));

            var duplicateSku = skus.GroupBy(s => s, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
            if (duplicateSku != null)
                errors.Add($"SKU '{duplicateSku.Key}' is used more than once on this product.");

            if (skus.Count > 0)
            {
                var lowered = skus.Select(s => s.ToLower()).ToList();
                var clash = await _context.ProductVariants.AsNoTracking()
                    .Where(v => v.ProductId != vm.ProductId && v.Sku != null && lowered.Contains(v.Sku.ToLower()))
                    .Select(v => v.Sku)
                    .FirstOrDefaultAsync();
                if (clash != null)
                    errors.Add($"SKU '{clash}' is already used by another product.");
            }

            // Removing stock needs an explicit confirmation (counted from the database, not the form).
            int discardUnits = removals.Sum(v => v.Stock);
            if (discardUnits > 0 && !vm.ConfirmDiscard)
                errors.Add($"Removing these variants will discard {discardUnits} units of stock. Tick the confirmation box to continue.");

            if (errors.Count > 0 || !ModelState.IsValid)
            {
                foreach (var message in errors.Distinct())
                    ModelState.AddModelError(string.Empty, message);
                return await RedisplayAsync(vm, product);
            }

            // ----- Apply -----
            foreach (var v in removals)
                _context.ProductVariants.Remove(v);

            foreach (var v in existing.Where(x => !removedIds.Contains(x.Id)))
            {
                if (updateRows.TryGetValue(v.Id, out var row))
                {
                    v.Sku = row.Sku;
                    v.Stock = row.Stock;
                }
                // Keep the legacy text columns in step with the master names (cart / Color Special read them).
                v.Size = v.SizeMaster?.Name ?? string.Empty;
                v.Color = v.ColorMaster?.Name ?? string.Empty;
            }

            foreach (var row in additions)
            {
                _context.ProductVariants.Add(new ProductVariant
                {
                    ProductId = vm.ProductId,
                    SizeId = row.SizeId,
                    ColorId = row.ColorId,
                    Size = row.SizeId.HasValue ? sizes[row.SizeId.Value].Name : string.Empty,
                    Color = row.ColorId.HasValue ? colors[row.ColorId.Value].Name : string.Empty,
                    Sku = row.Sku,
                    Stock = row.Stock
                });
            }

            try
            {
                await using var tx = await _context.Database.BeginTransactionAsync();

                // Carts holding a removed variant are cleared first, so no cart line points at a deleted variant.
                var removedList = removedIds.ToList();
                if (removedList.Count > 0)
                {
                    await _context.CartItems
                        .Where(c => c.VariantId != null && removedList.Contains(c.VariantId.Value))
                        .ExecuteDeleteAsync();
                }

                await _context.SaveChangesAsync();
                await tx.CommitAsync();
            }
            catch (DbUpdateException)
            {
                // Someone else saved a clashing combination or SKU at the same moment.
                ModelState.AddModelError(string.Empty, "Could not save: a combination or SKU was changed by someone else. Reload the page and try again.");
                return await RedisplayAsync(vm, product);
            }

            TempData["Success"] = $"Saved: {additions.Count} added, {updateRows.Count} updated, {removals.Count} removed.";
            //return RedirectToAction(nameof(Index), new { productId = vm.ProductId });
            return RedirectToAction("Index", "Products");
        }

        private async Task<IActionResult> RedisplayAsync(ManageVariantsViewModel vm, Product product)
        {
            await FillViewModelAsync(vm, product);
            return View("Index", vm);
        }

        // Fills display-only data: product info, row names, and the size / color checklists.
        private async Task FillViewModelAsync(ManageVariantsViewModel vm, Product product)
        {
            vm.ProductName = product.Name;
            vm.ProductSku = product.SKU;
            vm.ProductStockQuantity = product.StockQuantity;

            var allSizes = await _context.SizeMasters.AsNoTracking().ToListAsync();
            var allColors = await _context.ColorMasters.AsNoTracking().ToListAsync();
            var sizeById = allSizes.ToDictionary(s => s.Id);
            var colorById = allColors.ToDictionary(c => c.Id);

            foreach (var r in vm.Rows)
            {
                r.SizeName = r.SizeId.HasValue && sizeById.TryGetValue(r.SizeId.Value, out var s) ? s.Name : string.Empty;
                r.ColorName = r.ColorId.HasValue && colorById.TryGetValue(r.ColorId.Value, out var c) ? c.Name : string.Empty;
            }

            var usedSizeIds = vm.Rows.Where(r => r.SizeId.HasValue).Select(r => r.SizeId!.Value).ToHashSet();
            var usedColorIds = vm.Rows.Where(r => r.ColorId.HasValue).Select(r => r.ColorId!.Value).ToHashSet();

            // Inactive items are listed only when this product already uses them.
            vm.Sizes = allSizes
                .Where(s => s.IsActive || usedSizeIds.Contains(s.Id))
                .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .Select(s => new SizeChoiceViewModel
                {
                    Id = s.Id,
                    Name = s.Name,
                    IsActive = s.IsActive,
                    Selected = usedSizeIds.Contains(s.Id)
                })
                .ToList();

            vm.Colors = allColors
                .Where(c => c.IsActive || usedColorIds.Contains(c.Id))
                .OrderBy(c => c.Name)
                .Select(c => new ColorChoiceViewModel
                {
                    Id = c.Id,
                    Name = c.Name,
                    HexCode = c.HexCode != null && HexPattern.IsMatch(c.HexCode) ? c.HexCode : null,
                    IsActive = c.IsActive,
                    Selected = usedColorIds.Contains(c.Id)
                })
                .ToList();
        }

        private static string Describe(VariantRowViewModel row, Dictionary<int, SizeMaster> sizes, Dictionary<int, ColorMaster> colors)
        {
            var parts = new List<string>();
            if (row.SizeId.HasValue && sizes.TryGetValue(row.SizeId.Value, out var s)) parts.Add(s.Name);
            if (row.ColorId.HasValue && colors.TryGetValue(row.ColorId.Value, out var c)) parts.Add(c.Name);
            return string.Join(" / ", parts);
        }
    }
}