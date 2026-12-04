
using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class PatternsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PatternsController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var patterns = await _context.PatternMasters
                .OrderBy(p => p.Name).ToListAsync();

            ViewBag.UsageCounts = await _context.Products
                .Where(p => p.PatternId != null)
                .GroupBy(p => p.PatternId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(patterns);
        }

        public IActionResult Create() =>
            View("PatternForm", new PatternMaster());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description,IsActive")] PatternMaster pattern)
        {
            pattern.Name = (pattern.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(pattern.Name, 0);

            if (!ModelState.IsValid)
                return View("PatternForm", pattern);

            _context.PatternMasters.Add(pattern);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(pattern.Name),
                    "A pattern with this name already exists.");
                return View("PatternForm", pattern);
            }

            TempData["Success"] = $"Pattern '{pattern.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var pattern = await _context.PatternMasters.FindAsync(id);
            if (pattern is null) return NotFound();

            return View("PatternForm", pattern);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Description,IsActive")] PatternMaster pattern)
        {
            if (id != pattern.Id) return NotFound();

            var existing = await _context.PatternMasters.FindAsync(id);
            if (existing is null) return NotFound();

            pattern.Name = (pattern.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(pattern.Name, id);

            if (!ModelState.IsValid)
                return View("PatternForm", pattern);

            existing.Name = pattern.Name;
            existing.Description = pattern.Description;
            existing.IsActive = pattern.IsActive;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(pattern.Name),
                    "A pattern with this name already exists.");
                return View("PatternForm", pattern);
            }

            TempData["Success"] = $"Pattern '{pattern.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var pattern = await _context.PatternMasters.FindAsync(id);
            if (pattern is null) return NotFound();

            pattern.IsActive = !pattern.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Pattern '{pattern.Name}' is now {(pattern.IsActive ? "active" : "inactive")}.";

            return RedirectToAction(nameof(Index));
        }

        private async Task CheckDuplicateNameAsync(string name, int excludeId)
        {
            if (string.IsNullOrEmpty(name)) return;

            string lower = name.ToLower();

            bool exists = await _context.PatternMasters
                .AnyAsync(p => p.Name.ToLower() == lower && p.Id != excludeId);

            if (exists)
                ModelState.AddModelError(nameof(PatternMaster.Name),
                    $"A pattern named '{name}' already exists.");
        }
    }
}
