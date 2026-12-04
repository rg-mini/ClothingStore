
using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class FitsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FitsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var fits = await _context.FitMasters
                .OrderBy(f => f.Name).ToListAsync();

            ViewBag.UsageCounts = await _context.Products
                .Where(p => p.FitId != null)
                .GroupBy(p => p.FitId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(fits);
        }

        public IActionResult Create() =>
            View("FitForm", new FitMaster());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description,IsActive")] FitMaster fit)
        {
            fit.Name = (fit.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(fit.Name, 0);

            if (!ModelState.IsValid)
                return View("FitForm", fit);

            _context.FitMasters.Add(fit);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(fit.Name),
                    "A fit with this name already exists.");
                return View("FitForm", fit);
            }

            TempData["Success"] = $"Fit '{fit.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var fit = await _context.FitMasters.FindAsync(id);
            if (fit is null) return NotFound();

            return View("FitForm", fit);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Description,IsActive")] FitMaster fit)
        {
            if (id != fit.Id) return NotFound();

            var existing = await _context.FitMasters.FindAsync(id);
            if (existing is null) return NotFound();

            fit.Name = (fit.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(fit.Name, id);

            if (!ModelState.IsValid)
                return View("FitForm", fit);

            existing.Name = fit.Name;
            existing.Description = fit.Description;
            existing.IsActive = fit.IsActive;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(fit.Name),
                    "A fit with this name already exists.");
                return View("FitForm", fit);
            }

            TempData["Success"] = $"Fit '{fit.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var fit = await _context.FitMasters.FindAsync(id);
            if (fit is null) return NotFound();

            fit.IsActive = !fit.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Fit '{fit.Name}' is now {(fit.IsActive ? "active" : "inactive")}.";

            return RedirectToAction(nameof(Index));
        }

        private async Task CheckDuplicateNameAsync(string name, int excludeId)
        {
            if (string.IsNullOrEmpty(name)) return;

            string lower = name.ToLower();

            bool exists = await _context.FitMasters
                .AnyAsync(f => f.Name.ToLower() == lower && f.Id != excludeId);

            if (exists)
                ModelState.AddModelError(nameof(FitMaster.Name),
                    $"A fit named '{name}' already exists.");
        }
    }
}
