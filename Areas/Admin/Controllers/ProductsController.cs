using ClothingStore.Data;
using ClothingStore.Models;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ProductsController : Controller
    {
        private const int MaxImagesPerProduct = 8;
        private const long MaxImageBytes = 4 * 1024 * 1024;
        private const string ImageUrlPrefix = "/images/products/";
        private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp", ".gif" };

        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        public ProductsController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET: Admin/Products
        public async Task<IActionResult> Index()
        {
            var products = await _context.Products
                .Include(p => p.Category)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return View(products);
        }

        // GET: Admin/Products/Create
        public async Task<IActionResult> Create()
        {
            var vm = new ProductViewModel
            {
                Categories = await GetCategoryOptionsAsync()
            };
            await LoadFabricOptionsAsync(null);
            await LoadPatternOptionsAsync(null);
            await LoadFitOptionsAsync(null);
            await LoadStyleOptionsAsync(null);

            return View(vm);
        }

        // POST: Admin/Products/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(40_000_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 40_000_000)]
        public async Task<IActionResult> Create(ProductViewModel vm)
        {
            var files = (vm.ImageFiles ?? new List<IFormFile>()).Where(f => f.Length > 0).ToList();
            ValidateNewImages(files, existingKept: 0);

            await ValidateFabricAsync(vm.FabricId, null);
            await ValidatePatternAsync(vm.PatternId, null);
            await ValidateFitAsync(vm.FitId, null);
            await ValidateStyleAsync(vm.StyleId, null);

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();

                await LoadFabricOptionsAsync(vm.FabricId);
                await LoadPatternOptionsAsync(vm.PatternId);
                await LoadFitOptionsAsync(vm.FitId);
                await LoadStyleOptionsAsync(vm.StyleId);

                return View(vm);
            }

            var product = new Product
            {
                Name = vm.Name,
                Description = vm.Description,
                Price = vm.Price,
                SKU = vm.SKU,
                StockQuantity = vm.StockQuantity,
                IsActive = vm.IsActive,
                CategoryId = vm.CategoryId,
                CreatedAt = DateTime.UtcNow,
                TargetAudience = vm.TargetAudience!.Value,
                IsFeatured = vm.IsFeatured,

                FabricId = vm.FabricId,
                PatternId = vm.PatternId,
                FitId = vm.FitId,
                StyleId = vm.StyleId
            };

            var savedUrls = new List<string>();
            bool committed = false;
            try
            {
                int order = 0;
                foreach (var file in files)
                {
                    var url = await SaveImageAsync(file);
                    savedUrls.Add(url);
                    product.Images.Add(new ProductImage { ImageUrl = url, IsPrimary = order == 0, DisplayOrder = order });
                    order++;
                }
                product.ImageUrl = savedUrls.FirstOrDefault();

                _context.Products.Add(product);
                await _context.SaveChangesAsync();
                committed = true;
            }
            finally
            {
                // If anything failed, don't leave uploaded files behind.
                if (!committed)
                    foreach (var url in savedUrls) DeleteImageFile(url);
            }

            TempData["Success"] = "Product created successfully.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Products/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var product = await _context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product is null) return NotFound();

            var vm = new ProductViewModel
            {
                Id = product.Id,
                Name = product.Name,
                Description = product.Description,
                Price = product.Price,
                SKU = product.SKU,
                StockQuantity = product.StockQuantity,
                IsActive = product.IsActive,
                CategoryId = product.CategoryId,
                TargetAudience = product.TargetAudience,
                IsFeatured = product.IsFeatured,

                FabricId = product.FabricId,
                PatternId = product.PatternId,
                FitId = product.FitId,
                StyleId = product.StyleId,
                Categories = await GetCategoryOptionsAsync()
            };

            await LoadFabricOptionsAsync(product.FabricId);
            await LoadPatternOptionsAsync(product.PatternId);
            await LoadFitOptionsAsync(product.FitId);
            await LoadStyleOptionsAsync(product.StyleId);
            FillExistingImages(vm, product);

            return View(vm);
        }

        // POST: Admin/Products/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(40_000_000)]
        [RequestFormLimits(MultipartBodyLengthLimit = 40_000_000)]
        public async Task<IActionResult> Edit(int id, ProductViewModel vm)
        {
            if (id != vm.Id) return NotFound();

            var product = await _context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);
            if (product is null) return NotFound();


            // Validate product attributes
            var currentFabricId = product.FabricId;
            var currentPatternId = product.PatternId;
            var currentFitId = product.FitId;
            var currentStyleId = product.StyleId;

            await ValidateFabricAsync(vm.FabricId, currentFabricId);
            await ValidatePatternAsync(vm.PatternId, currentPatternId);
            await ValidateFitAsync(vm.FitId, currentFitId);
            await ValidateStyleAsync(vm.StyleId, currentStyleId);

            var files = (vm.ImageFiles ?? new List<IFormFile>()).Where(f => f.Length > 0).ToList();

            // Only pictures that really belong to this product can be removed.
            var removeIds = (vm.RemoveImageIds ?? new List<int>())
                .Intersect(product.Images.Select(i => i.Id))
                .ToHashSet();

            ValidateNewImages(files, existingKept: product.Images.Count - removeIds.Count);

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();

                await LoadFabricOptionsAsync(vm.FabricId ?? currentFabricId);
                await LoadPatternOptionsAsync(vm.PatternId ?? currentPatternId);
                await LoadFitOptionsAsync(vm.FitId ?? currentFitId);
                await LoadStyleOptionsAsync(vm.StyleId ?? currentStyleId);

                FillExistingImages(vm, product);
                return View(vm);
            }

            product.Name = vm.Name;
            product.Description = vm.Description;
            product.Price = vm.Price;
            product.SKU = vm.SKU;
            product.StockQuantity = vm.StockQuantity;
            product.IsActive = vm.IsActive;
            product.CategoryId = vm.CategoryId;
            product.TargetAudience = vm.TargetAudience!.Value;
            product.IsFeatured = vm.IsFeatured;

            product.FabricId = vm.FabricId;
            product.PatternId = vm.PatternId;
            product.FitId = vm.FitId;
            product.StyleId = vm.StyleId;

            var toRemove = product.Images.Where(i => removeIds.Contains(i.Id)).ToList();
            var remaining = product.Images.Where(i => !removeIds.Contains(i.Id)).ToList();
            var removedUrls = toRemove.Select(i => i.ImageUrl).ToList();
            var savedUrls = new List<string>();
            bool committed = false;

            try
            {
                _context.ProductImages.RemoveRange(toRemove);

                int nextOrder = remaining.Any() ? remaining.Max(i => i.DisplayOrder) + 1 : 0;
                var added = new List<ProductImage>();
                foreach (var file in files)
                {
                    var url = await SaveImageAsync(file);
                    savedUrls.Add(url);
                    var image = new ProductImage { ImageUrl = url, DisplayOrder = nextOrder++ };
                    added.Add(image);
                    product.Images.Add(image);
                }

                // Exactly one main picture: the chosen one, else the current one, else the first remaining, else the first new.
                ProductImage? primary = vm.PrimaryImageId.HasValue
                    ? remaining.FirstOrDefault(i => i.Id == vm.PrimaryImageId.Value)
                    : null;
                primary ??= remaining.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).ThenBy(i => i.Id).FirstOrDefault();
                primary ??= added.FirstOrDefault();

                foreach (var image in remaining.Concat(added))
                    image.IsPrimary = ReferenceEquals(image, primary);

                product.ImageUrl = primary?.ImageUrl;   // keeps cart, wishlist and homepage in step

                await _context.SaveChangesAsync();
                committed = true;
            }
            finally
            {
                if (!committed)
                    foreach (var url in savedUrls) DeleteImageFile(url);
            }

            // Files of removed pictures are deleted only after the database change succeeded.
            await DeleteFilesIfUnusedAsync(removedUrls);

            TempData["Success"] = "Product updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Products/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            var product = await _context.Products
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product is null) return NotFound();

            ViewBag.OrderCount = await _context.OrderItems
                .Where(oi => oi.ProductId == id)
                .Select(oi => oi.OrderId)
                .Distinct()
                .CountAsync();

            return View(product);
        }

        // POST: Admin/Products/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var product = await _context.Products
                .Include(p => p.Images)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product is null) return RedirectToAction(nameof(Index));

            // Past orders must keep their lines, so a product that was ever ordered can't be deleted.
            if (await _context.OrderItems.AnyAsync(oi => oi.ProductId == id))
            {
                TempData["Error"] = $"'{product.Name}' appears in past orders, so it can't be deleted. Deactivate it instead (untick Active in Edit) to hide it from the shop and keep your order history.";
                return RedirectToAction(nameof(Index));
            }

            var urls = product.Images.Select(i => i.ImageUrl)
                .Append(product.ImageUrl ?? string.Empty)
                .Where(u => !string.IsNullOrEmpty(u))
                .ToList();

            try
            {
                await _context.CartItems.Where(c => c.ProductId == id).ExecuteDeleteAsync();
                _context.Products.Remove(product);
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // An order was placed for this product a moment ago; the database refused the delete.
                TempData["Error"] = "This product was just ordered, so it can't be deleted. Deactivate it instead.";
                return RedirectToAction(nameof(Index));
            }

            await DeleteFilesIfUnusedAsync(urls);
            TempData["Success"] = "Product deleted.";
            return RedirectToAction(nameof(Index));
        }

        // ----- helpers -----

        private async Task<List<CategoryOption>> GetCategoryOptionsAsync()
        {
            return await _context.Categories
                .Select(c => new CategoryOption { Id = c.Id, Name = c.Name })
                .ToListAsync();
        }
        // Active fabrics, plus the one this product already has (even if it was deactivated since), so editing never drops it silently.
        private async Task LoadFabricOptionsAsync(int? currentFabricId)
        {
            ViewBag.FabricOptions = await _context.FabricMasters
                .Where(f => f.IsActive || f.Id == currentFabricId)
                .OrderBy(f => f.Name)
                .Select(f => new SelectListItem(f.IsActive ? f.Name : f.Name + " (inactive)", f.Id.ToString()))
                .ToListAsync();
        }

        // A new choice must be an active fabric. Keeping the product's existing fabric is always allowed.
        private async Task ValidateFabricAsync(int? fabricId, int? existingFabricId)
        {
            if (fabricId is null || fabricId == existingFabricId) return;

            bool ok = await _context.FabricMasters.AnyAsync(f => f.Id == fabricId && f.IsActive);
            if (!ok) ModelState.AddModelError(nameof(ProductViewModel.FabricId), "Please choose a valid fabric.");
        }

        // Active patterns, plus the product's existing pattern (even if inactive).
        private async Task LoadPatternOptionsAsync(int? currentPatternId)
        {
            ViewBag.PatternOptions = await _context.PatternMasters
                .Where(p => p.IsActive || p.Id == currentPatternId)
                .OrderBy(p => p.Name)
                .Select(p => new SelectListItem(
                    p.IsActive ? p.Name : p.Name + " (inactive)",
                    p.Id.ToString()))
                .ToListAsync();
        }

        // A new choice must be active. Keeping the existing pattern is allowed.
        private async Task ValidatePatternAsync(int? patternId, int? existingPatternId)
        {
            if (patternId is null || patternId == existingPatternId) return;

            bool ok = await _context.PatternMasters
                .AnyAsync(p => p.Id == patternId && p.IsActive);

            if (!ok)
                ModelState.AddModelError(nameof(ProductViewModel.PatternId),
                    "Please choose a valid pattern.");
        }
        private async Task LoadFitOptionsAsync(int? currentFitId)
        {
            ViewBag.FitOptions = await _context.FitMasters
                .Where(f => f.IsActive || f.Id == currentFitId)
                .OrderBy(f => f.Name)
                .Select(f => new SelectListItem(
                    f.IsActive ? f.Name : f.Name + " (inactive)",
                    f.Id.ToString()))
                .ToListAsync();
        }

        private async Task ValidateFitAsync(int? fitId, int? existingFitId)
        {
            if (fitId is null || fitId == existingFitId) return;

            bool ok = await _context.FitMasters
                .AnyAsync(f => f.Id == fitId && f.IsActive);

            if (!ok)
                ModelState.AddModelError(nameof(ProductViewModel.FitId),
                    "Please choose a valid fit.");
        }
        private async Task LoadStyleOptionsAsync(int? currentStyleId)
        {
            ViewBag.StyleOptions = await _context.StyleMasters
                .Where(s => s.IsActive || s.Id == currentStyleId)
                .OrderBy(s => s.Name)
                .Select(s => new SelectListItem(
                    s.IsActive ? s.Name : s.Name + " (inactive)",
                    s.Id.ToString()))
                .ToListAsync();
        }

        private async Task ValidateStyleAsync(int? styleId, int? existingStyleId)
        {
            if (styleId is null || styleId == existingStyleId) return;

            bool ok = await _context.StyleMasters
                .AnyAsync(s => s.Id == styleId && s.IsActive);

            if (!ok)
                ModelState.AddModelError(nameof(ProductViewModel.StyleId),
                    "Please choose a valid style.");
        }
        //---------------------------------
        private static List<ProductImage> OrderedImages(Product product) =>
            product.Images.OrderByDescending(i => i.IsPrimary).ThenBy(i => i.DisplayOrder).ThenBy(i => i.Id).ToList();

        private static void FillExistingImages(ProductViewModel vm, Product product)
        {
            vm.ExistingImages = OrderedImages(product)
                .Select(i => new ProductImageViewModel { Id = i.Id, ImageUrl = i.ImageUrl, IsPrimary = i.IsPrimary })
                .ToList();
            vm.PrimaryImageId ??= product.Images.FirstOrDefault(i => i.IsPrimary)?.Id;
        }

        private void ValidateNewImages(List<IFormFile> files, int existingKept)
        {
            string key = nameof(ProductViewModel.ImageFiles);

            if (existingKept + files.Count > MaxImagesPerProduct)
                ModelState.AddModelError(key, $"A product can have at most {MaxImagesPerProduct} pictures.");

            foreach (var file in files)
            {
                string name = Path.GetFileName(file.FileName);
                string ext = Path.GetExtension(name).ToLowerInvariant();

                if (!AllowedExtensions.Contains(ext))
                    ModelState.AddModelError(key, $"'{name}' is not a supported picture type (use JPG, PNG, WEBP or GIF).");
                else if (file.Length > MaxImageBytes)
                    ModelState.AddModelError(key, $"'{name}' is larger than 4 MB.");
            }
        }

        // The stored name is random; the visitor's file name is never used.
        private async Task<string> SaveImageAsync(IFormFile file)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "images", "products");
            Directory.CreateDirectory(uploadsFolder);

            string ext = Path.GetExtension(file.FileName).ToLowerInvariant();   // already validated
            string fileName = $"{Guid.NewGuid():N}{ext}";

            await using var stream = new FileStream(Path.Combine(uploadsFolder, fileName), FileMode.CreateNew);
            await file.CopyToAsync(stream);

            return ImageUrlPrefix + fileName;
        }

        // Deletes a file only if nothing in the database still points at it.
        private async Task DeleteFilesIfUnusedAsync(IEnumerable<string> urls)
        {
            foreach (var url in urls.Distinct())
            {
                bool stillUsed = await _context.ProductImages.AnyAsync(i => i.ImageUrl == url)
                              || await _context.Products.AnyAsync(p => p.ImageUrl == url);
                if (!stillUsed) DeleteImageFile(url);
            }
        }

        private void DeleteImageFile(string? url)
        {
            if (string.IsNullOrEmpty(url) || !url.StartsWith(ImageUrlPrefix, StringComparison.Ordinal)) return;

            string folder = Path.GetFullPath(Path.Combine(_env.WebRootPath, "images", "products"));
            string full = Path.GetFullPath(Path.Combine(folder, url.Substring(ImageUrlPrefix.Length)));

            // Never delete anything outside the pictures folder.
            if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;

            try { if (System.IO.File.Exists(full)) System.IO.File.Delete(full); }
            catch (IOException) { /* best effort */ }
            catch (UnauthorizedAccessException) { /* best effort */ }
        }
    }
}