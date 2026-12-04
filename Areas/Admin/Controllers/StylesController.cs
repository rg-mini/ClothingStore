
using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class StylesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public StylesController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            var styles = await _context.StyleMasters
                .OrderBy(s => s.Name).ToListAsync();

            ViewBag.UsageCounts = await _context.Products
                .Where(p => p.StyleId != null)
                .GroupBy(p => p.StyleId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(styles);
        }

        public IActionResult Create() =>
            View("StyleForm", new StyleMaster());

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("Name,Description,IsActive")] StyleMaster style)
        {
            style.Name = (style.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(style.Name, 0);

            if (!ModelState.IsValid)
                return View("StyleForm", style);

            _context.StyleMasters.Add(style);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(style.Name),
                    "A style with this name already exists.");
                return View("StyleForm", style);
            }

            TempData["Success"] = $"Style '{style.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        public async Task<IActionResult> Edit(int id)
        {
            var style = await _context.StyleMasters.FindAsync(id);
            if (style is null) return NotFound();

            return View("StyleForm", style);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            int id,
            [Bind("Id,Name,Description,IsActive")] StyleMaster style)
        {
            if (id != style.Id) return NotFound();

            var existing = await _context.StyleMasters.FindAsync(id);
            if (existing is null) return NotFound();

            style.Name = (style.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(style.Name, id);

            if (!ModelState.IsValid)
                return View("StyleForm", style);

            existing.Name = style.Name;
            existing.Description = style.Description;
            existing.IsActive = style.IsActive;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(style.Name),
                    "A style with this name already exists.");
                return View("StyleForm", style);
            }

            TempData["Success"] = $"Style '{style.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var style = await _context.StyleMasters.FindAsync(id);
            if (style is null) return NotFound();

            style.IsActive = !style.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] =
                $"Style '{style.Name}' is now {(style.IsActive ? "active" : "inactive")}.";

            return RedirectToAction(nameof(Index));
        }

        private async Task CheckDuplicateNameAsync(string name, int excludeId)
        {
            if (string.IsNullOrEmpty(name)) return;

            string lower = name.ToLower();

            bool exists = await _context.StyleMasters
                .AnyAsync(s => s.Name.ToLower() == lower && s.Id != excludeId);

            if (exists)
                ModelState.AddModelError(nameof(StyleMaster.Name),
                    $"A style named '{name}' already exists.");
        }
    }
}
