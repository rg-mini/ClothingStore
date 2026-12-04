using ClothingStore.Data;
using ClothingStore.Models.Sales;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SaleCampaignsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SaleCampaignsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/SaleCampaigns
        public async Task<IActionResult> Index()
        {
            var campaigns = await _context.SaleCampaigns
                .Include(c => c.Category)
                .OrderByDescending(c => c.StartDate)
                .ToListAsync();

            return View(campaigns);
        }

        // GET: Admin/SaleCampaigns/Create
        public async Task<IActionResult> Create()
        {
            var vm = new SaleCampaignViewModel
            {
                Categories = await GetCategoryOptionsAsync()
     
            };
            return View("CampaignForm", vm);
        }

        // POST: Admin/SaleCampaigns/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SaleCampaignViewModel vm)
        {
            ValidateCampaign(vm);

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();
             
                return View("CampaignForm", vm);
            }

            var campaign = new SaleCampaign
            {
                Name = vm.Name,
                Description = vm.Description,
                DiscountPercentage = vm.DiscountPercentage,
                StartDate = vm.StartDate,
                EndDate = vm.EndDate,
                IsActive = vm.IsActive,
                ApplyToType = vm.ApplyToType,
                CategoryId = vm.ApplyToType == ApplyToType.Category ? vm.CategoryId : null
            };

            _context.SaleCampaigns.Add(campaign);
            await _context.SaveChangesAsync();

            if (vm.ApplyToType == ApplyToType.SelectedProducts && vm.SelectedProductIds.Any())
            {
                foreach (var productId in vm.SelectedProductIds)
                {
                    _context.SaleCampaignProducts.Add(new SaleCampaignProduct
                    {
                        SaleCampaignId = campaign.Id,
                        ProductId = productId
                    });
                }
                await _context.SaveChangesAsync();
            }

            TempData["Success"] = "Campaign created.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/SaleCampaigns/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var campaign = await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (campaign is null) return NotFound();

            var vm = new SaleCampaignViewModel
            {
                Id = campaign.Id,
                Name = campaign.Name,
                Description = campaign.Description,
                DiscountPercentage = campaign.DiscountPercentage,
                StartDate = campaign.StartDate,
                EndDate = campaign.EndDate,
                IsActive = campaign.IsActive,
                ApplyToType = campaign.ApplyToType,
                CategoryId = campaign.CategoryId,
                SelectedProductIds = campaign.SelectedProducts.Select(sp => sp.ProductId).ToList(),
                Categories = await GetCategoryOptionsAsync()
     
            };

            return View("CampaignForm", vm);
        }

        // POST: Admin/SaleCampaigns/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, SaleCampaignViewModel vm)
        {
            if (id != vm.Id) return NotFound();

            ValidateCampaign(vm);

            if (!ModelState.IsValid)
            {
                vm.Categories = await GetCategoryOptionsAsync();
               
                return View("CampaignForm", vm);
            }

            var campaign = await _context.SaleCampaigns
                .Include(c => c.SelectedProducts)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (campaign is null) return NotFound();

            campaign.Name = vm.Name;
            campaign.Description = vm.Description;
            campaign.DiscountPercentage = vm.DiscountPercentage;
            campaign.StartDate = vm.StartDate;
            campaign.EndDate = vm.EndDate;
            campaign.IsActive = vm.IsActive;
            campaign.ApplyToType = vm.ApplyToType;
            campaign.CategoryId = vm.ApplyToType == ApplyToType.Category ? vm.CategoryId : null;

            // Replace the selected-products mapping entirely rather than diffing — simplest correct approach
            _context.SaleCampaignProducts.RemoveRange(campaign.SelectedProducts);
            if (vm.ApplyToType == ApplyToType.SelectedProducts && vm.SelectedProductIds.Any())
            {
                foreach (var productId in vm.SelectedProductIds)
                {
                    _context.SaleCampaignProducts.Add(new SaleCampaignProduct
                    {
                        SaleCampaignId = campaign.Id,
                        ProductId = productId
                    });
                }
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = "Campaign updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/SaleCampaigns/ToggleActive
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var campaign = await _context.SaleCampaigns.FindAsync(id);
            if (campaign is not null)
            {
                campaign.IsActive = !campaign.IsActive;
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/SaleCampaigns/Delete/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var campaign = await _context.SaleCampaigns.FindAsync(id);
            if (campaign is not null)
            {
                _context.SaleCampaigns.Remove(campaign);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Campaign deleted.";
            }
            return RedirectToAction(nameof(Index));
        }

        private void ValidateCampaign(SaleCampaignViewModel vm)
        {
            if (vm.EndDate < vm.StartDate)
                ModelState.AddModelError(nameof(vm.EndDate), "End date cannot be before start date.");

            if (vm.ApplyToType == ApplyToType.Category && vm.CategoryId is null)
                ModelState.AddModelError(nameof(vm.CategoryId), "Please select a category.");

            if (vm.ApplyToType == ApplyToType.SelectedProducts && !vm.SelectedProductIds.Any())
                ModelState.AddModelError(nameof(vm.SelectedProductIds), "Please select at least one product.");
        }

        private async Task<List<CategoryOption>> GetCategoryOptionsAsync()
        {
            return await _context.Categories
                .Select(c => new CategoryOption { Id = c.Id, Name = c.Name })
                .ToListAsync();
        }


        // GET: Admin/SaleCampaigns/SearchProducts?term=shirt
        [HttpGet]
        public async Task<IActionResult> SearchProducts(string? term)
        {
            var query = _context.Products.AsQueryable();

            if (!string.IsNullOrWhiteSpace(term))
            {
                query = query.Where(p => p.Name.Contains(term) || p.SKU.Contains(term));
            }

            var results = await query
                .OrderBy(p => p.Name)
                .Take(20)
                .Select(p => new { id = p.Id, name = p.Name, sku = p.SKU })
                .ToListAsync();

            return Json(results);
        }
        // GET: Admin/SaleCampaigns/GetProductsByIds?ids=1,2,3
        [HttpGet]
        public async Task<IActionResult> GetProductsByIds(string ids)
        {
            var idList = (ids ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var n) ? n : (int?)null)
                .Where(n => n.HasValue)
                .Select(n => n!.Value)
                .ToList();

            if (!idList.Any()) return Json(new List<object>());

            var results = await _context.Products
                .Where(p => idList.Contains(p.Id))
                .Select(p => new { id = p.Id, name = p.Name, sku = p.SKU })
                .ToListAsync();

            return Json(results);
        }
    }
}