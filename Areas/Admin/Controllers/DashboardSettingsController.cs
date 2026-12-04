using ClothingStore.Data;
using ClothingStore.Models.Dashboard;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class DashboardSettingsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _env;

        public DashboardSettingsController(ApplicationDbContext context, IWebHostEnvironment env)
        {
            _context = context;
            _env = env;
        }

        // GET: Admin/DashboardSettings
        public async Task<IActionResult> Index()
        {
            var settings = await _context.DashboardSettings.FirstAsync();

            var vm = new DashboardAdminViewModel
            {
                SettingsId = settings.Id,
                ActiveTemplate = settings.ActiveTemplate,
                LogoUrl = settings.LogoUrl,
                ColorSpecialColor = settings.ColorSpecialColor,
                ColorSpecialText = settings.ColorSpecialText,
                ShowNewArrivals = settings.ShowNewArrivals,
                ShowBestSellers = settings.ShowBestSellers,
                ShowRecommendations = settings.ShowRecommendations,
                ShowPromotion = settings.ShowPromotion,
                Banners = await _context.Banners.OrderBy(b => b.DisplayOrder).ToListAsync(),
                GenderSections = await _context.GenderSections.Include(g => g.Category).OrderBy(g => g.DisplayOrder).ToListAsync(),
                CategoryShowcaseItems = await _context.CategoryShowcaseItems.Include(c => c.Category).OrderBy(c => c.DisplayOrder).ToListAsync(),
                AllCategories = await _context.Categories.Select(c => new CategoryOption { Id = c.Id, Name = c.Name }).ToListAsync(),
                // Promotional Section
                PromotionTitle = settings.PromotionTitle,
                PromotionText = settings.PromotionText,
                PromotionButtonText = settings.PromotionButtonText,
                PromotionLinkUrl = settings.PromotionLinkUrl,
                PromotionImageUrl = settings.PromotionImageUrl
            };

            return View(vm);
        }

        // POST: Admin/DashboardSettings/UpdateGeneral
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateGeneral(DashboardTemplate activeTemplate, string colorSpecialColor, string? colorSpecialText,
            bool showNewArrivals, bool showBestSellers, bool showRecommendations, bool showPromotion)
        {
            var settings = await _context.DashboardSettings.FirstAsync();

            settings.ActiveTemplate = activeTemplate;
            settings.ColorSpecialColor = colorSpecialColor;
            settings.ColorSpecialText = colorSpecialText;
            settings.ShowNewArrivals = showNewArrivals;
            settings.ShowBestSellers = showBestSellers;
            settings.ShowRecommendations = showRecommendations;
            settings.ShowPromotion = showPromotion;

            await _context.SaveChangesAsync();
            TempData["Success"] = "Dashboard settings updated.";
            return RedirectToAction(nameof(Index));
        }


        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePromotion(string? promotionTitle, string? promotionText,
    string? promotionButtonText, string? promotionLinkUrl, IFormFile? promotionImage)
        {
            var settings = await _context.DashboardSettings.FirstAsync();

            settings.PromotionTitle = promotionTitle;
            settings.PromotionText = promotionText;
            settings.PromotionButtonText = promotionButtonText;
            settings.PromotionLinkUrl = promotionLinkUrl;



            if (promotionImage is not null)
                settings.PromotionImageUrl = await SaveImageAsync(promotionImage, "promotion");

            await _context.SaveChangesAsync();
            TempData["Success"] = "Promotion updated.";
            return RedirectToAction(nameof(Index));
        }


        private const long MaxLogoBytes = 1 * 1024 * 1024;
        private static readonly string[] LogoExtensions = { ".png", ".webp", ".jpg", ".jpeg" };

        // POST: Admin/DashboardSettings/UpdateLogo
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(2_000_000)]
        public async Task<IActionResult> UpdateLogo(IFormFile? logoFile)
        {
            if (logoFile is null || logoFile.Length == 0)
            {
                TempData["Error"] = "Please choose a logo file.";
                return RedirectToAction(nameof(Index));
            }

            string ext = Path.GetExtension(logoFile.FileName).ToLowerInvariant();
            if (!LogoExtensions.Contains(ext))
            {
                TempData["Error"] = "The logo must be a PNG, WEBP or JPG file.";
                return RedirectToAction(nameof(Index));
            }
            if (logoFile.Length > MaxLogoBytes)
            {
                TempData["Error"] = "The logo must be 1 MB or smaller.";
                return RedirectToAction(nameof(Index));
            }

            var settings = await _context.DashboardSettings.FirstAsync();
            string? oldUrl = settings.LogoUrl;

            // Random file name: the visitor's own name is never used.
            string folder = Path.Combine(_env.WebRootPath, "images", "brand");
            Directory.CreateDirectory(folder);
            string fileName = $"{Guid.NewGuid():N}{ext}";
            string path = Path.Combine(folder, fileName);

            await using (var stream = new FileStream(path, FileMode.CreateNew))
                await logoFile.CopyToAsync(stream);

            settings.LogoUrl = $"/images/brand/{fileName}";
            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                System.IO.File.Delete(path);   // don't leave an unused file behind
                throw;
            }

            DeleteBrandFile(oldUrl);
            TempData["Success"] = "Logo updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/DashboardSettings/RemoveLogo
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveLogo()
        {
            var settings = await _context.DashboardSettings.FirstAsync();
            string? oldUrl = settings.LogoUrl;

            settings.LogoUrl = null;
            await _context.SaveChangesAsync();

            DeleteBrandFile(oldUrl);
            TempData["Success"] = "Logo removed. The site name is shown instead.";
            return RedirectToAction(nameof(Index));
        }

        // Deletes a previous logo file, only from the brand folder.
        private void DeleteBrandFile(string? url)
        {
            const string prefix = "/images/brand/";
            if (string.IsNullOrEmpty(url) || !url.StartsWith(prefix, StringComparison.Ordinal)) return;

            string folder = Path.GetFullPath(Path.Combine(_env.WebRootPath, "images", "brand"));
            string full = Path.GetFullPath(Path.Combine(folder, url.Substring(prefix.Length)));
            if (!full.StartsWith(folder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return;

            try { if (System.IO.File.Exists(full)) System.IO.File.Delete(full); }
            catch (IOException) { /* best effort */ }
            catch (UnauthorizedAccessException) { /* best effort */ }
        }
        // ---------- BANNERS ----------

        public IActionResult CreateBanner() => View("BannerForm", new BannerFormViewModel());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateBanner(BannerFormViewModel vm)
        {
            if (vm.ImageFile is null)
                ModelState.AddModelError(nameof(vm.ImageFile), "An image is required.");

            if (!ModelState.IsValid) return View("BannerForm", vm);

            var banner = new Banner
            {
                Title = vm.Title,
                Subtitle = vm.Subtitle,
                ButtonText = vm.ButtonText,
                LinkUrl = vm.LinkUrl,
                DisplayOrder = vm.DisplayOrder,
                IsActive = vm.IsActive,
                ImageUrl = await SaveImageAsync(vm.ImageFile!, "banners")
            };

            _context.Banners.Add(banner);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Banner created.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> EditBanner(int id)
        {
            var banner = await _context.Banners.FindAsync(id);
            if (banner is null) return NotFound();

            return View("BannerForm", new BannerFormViewModel
            {
                Id = banner.Id,
                Title = banner.Title,
                Subtitle = banner.Subtitle,
                ButtonText = banner.ButtonText,
                LinkUrl = banner.LinkUrl,
                DisplayOrder = banner.DisplayOrder,
                IsActive = banner.IsActive,
                ExistingImageUrl = banner.ImageUrl
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditBanner(int id, BannerFormViewModel vm)
        {
            if (id != vm.Id) return NotFound();
            if (!ModelState.IsValid) return View("BannerForm", vm);

            var banner = await _context.Banners.FindAsync(id);
            if (banner is null) return NotFound();

            banner.Title = vm.Title;
            banner.Subtitle = vm.Subtitle;
            banner.ButtonText = vm.ButtonText;
            banner.LinkUrl = vm.LinkUrl;
            banner.DisplayOrder = vm.DisplayOrder;
            banner.IsActive = vm.IsActive;

            if (vm.ImageFile is not null)
                banner.ImageUrl = await SaveImageAsync(vm.ImageFile, "banners");

            await _context.SaveChangesAsync();
            TempData["Success"] = "Banner updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBanner(int id)
        {
            var banner = await _context.Banners.FindAsync(id);
            if (banner is not null)
            {
                _context.Banners.Remove(banner);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Banner deleted.";
            }
            return RedirectToAction(nameof(Index));
        }

        // ---------- GENDER SECTIONS ----------

        public async Task<IActionResult> CreateGenderSection()
        {
            var vm = new GenderSectionFormViewModel { Categories = await GetCategoryOptionsAsync() };
            return View("GenderSectionForm", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateGenderSection(GenderSectionFormViewModel vm)
        {
            if (vm.ImageFile is null)
                ModelState.AddModelError(nameof(vm.ImageFile), "An image is required.");

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();
                return View("GenderSectionForm", vm);
            }

            var section = new GenderSection
            {
                Gender = vm.Gender,
                Title = vm.Title,
                CategoryId = vm.CategoryId,
                DisplayOrder = vm.DisplayOrder,
                IsActive = vm.IsActive,
                ImageUrl = await SaveImageAsync(vm.ImageFile!, "gender")
            };

            _context.GenderSections.Add(section);
            await _context.SaveChangesAsync();
            TempData["Success"] = "Gender section created.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> EditGenderSection(int id)
        {
            var section = await _context.GenderSections.FindAsync(id);
            if (section is null) return NotFound();

            return View("GenderSectionForm", new GenderSectionFormViewModel
            {
                Id = section.Id,
                Gender = section.Gender,
                Title = section.Title,
                CategoryId = section.CategoryId,
                DisplayOrder = section.DisplayOrder,
                IsActive = section.IsActive,
                ExistingImageUrl = section.ImageUrl,
                Categories = await GetCategoryOptionsAsync()
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditGenderSection(int id, GenderSectionFormViewModel vm)
        {
            if (id != vm.Id) return NotFound();

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();
                return View("GenderSectionForm", vm);
            }

            var section = await _context.GenderSections.FindAsync(id);
            if (section is null) return NotFound();

            section.Gender = vm.Gender;
            section.Title = vm.Title;
            section.CategoryId = vm.CategoryId;
            section.DisplayOrder = vm.DisplayOrder;
            section.IsActive = vm.IsActive;

            if (vm.ImageFile is not null)
                section.ImageUrl = await SaveImageAsync(vm.ImageFile, "gender");

            await _context.SaveChangesAsync();
            TempData["Success"] = "Gender section updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteGenderSection(int id)
        {
            var section = await _context.GenderSections.FindAsync(id);
            if (section is not null)
            {
                _context.GenderSections.Remove(section);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Gender section deleted.";
            }
            return RedirectToAction(nameof(Index));
        }

        // ---------- CATEGORY SHOWCASE ----------

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddCategoryShowcase(int categoryId, int displayOrder)
        {
            bool alreadyExists = await _context.CategoryShowcaseItems.AnyAsync(c => c.CategoryId == categoryId);
            if (!alreadyExists)
            {
                _context.CategoryShowcaseItems.Add(new CategoryShowcaseItem
                {
                    CategoryId = categoryId,
                    DisplayOrder = displayOrder,
                    IsActive = true
                });
                await _context.SaveChangesAsync();
                TempData["Success"] = "Category added to showcase.";
            }
            else
            {
                TempData["Error"] = "That category is already in the showcase.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveCategoryShowcase(int id)
        {
            var item = await _context.CategoryShowcaseItems.FindAsync(id);
            if (item is not null)
            {
                _context.CategoryShowcaseItems.Remove(item);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Category removed from showcase.";
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleCategoryShowcase(int id)
        {
            var item = await _context.CategoryShowcaseItems.FindAsync(id);
            if (item is not null)
            {
                item.IsActive = !item.IsActive;
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // ---------- helpers ----------

        private async Task<List<CategoryOption>> GetCategoryOptionsAsync()
        {
            return await _context.Categories
                .Select(c => new CategoryOption { Id = c.Id, Name = c.Name })
                .ToListAsync();
        }

        private async Task<string> SaveImageAsync(IFormFile file, string subfolder)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "images", subfolder);
            Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = $"{Guid.NewGuid()}_{Path.GetFileName(file.FileName)}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);

            return $"/images/{subfolder}/{uniqueFileName}";
        }
    }
}