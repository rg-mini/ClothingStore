using System.Text.RegularExpressions;
using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class ColorsController : Controller
    {
        private static readonly Regex HexPattern = new("^#[0-9A-Fa-f]{6}$");
        private readonly ApplicationDbContext _context;

        public ColorsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/Colors
        public async Task<IActionResult> Index()
        {
            var colors = await _context.ColorMasters
                .OrderBy(c => c.Name)
                .ToListAsync();

            ViewBag.UsageCounts = await _context.ProductVariants
                .Where(v => v.ColorId != null)
                .GroupBy(v => v.ColorId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(colors);
        }

        // GET: Admin/Colors/Create
        public IActionResult Create()
        {
            return View("ColorForm", new ColorMaster());
        }

        // POST: Admin/Colors/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,HexCode,IsActive")] ColorMaster color)
        {
            await NormalizeAndValidateAsync(color, excludeId: 0);

            if (!ModelState.IsValid) return View("ColorForm", color);

            _context.ColorMasters.Add(color);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two admins adding the same name at once: the unique index catches it.
                ModelState.AddModelError(nameof(color.Name), "A color with this name already exists.");
                return View("ColorForm", color);
            }

            TempData["Success"] = $"Color '{color.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Colors/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var color = await _context.ColorMasters.FindAsync(id);
            if (color is null) return NotFound();
            return View("ColorForm", color);
        }

        // POST: Admin/Colors/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,HexCode,IsActive")] ColorMaster color)
        {
            if (id != color.Id) return NotFound();

            var existing = await _context.ColorMasters.FindAsync(id);
            if (existing is null) return NotFound();

            await NormalizeAndValidateAsync(color, excludeId: id);

            if (!ModelState.IsValid) return View("ColorForm", color);

            string oldName = existing.Name;
            bool renamed = !string.Equals(oldName, color.Name, StringComparison.Ordinal);

            existing.Name = color.Name;
            existing.HexCode = color.HexCode;
            existing.IsActive = color.IsActive;

            try
            {
                await using var tx = await _context.Database.BeginTransactionAsync();
                await _context.SaveChangesAsync();

                if (renamed)
                {
                    string newName = color.Name;
                    string oldLower = oldName.ToLower();

                    // Keep the legacy text column in step with the master name (cart/Color Special read it).
                    await _context.ProductVariants
                        .Where(v => v.ColorId == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.Color, newName));

                    // If the homepage "Color Special" was set to this color, keep it pointing here.
                    await _context.DashboardSettings
                        .Where(d => d.ColorSpecialColor.ToLower() == oldLower)
                        .ExecuteUpdateAsync(s => s.SetProperty(d => d.ColorSpecialColor, newName));
                }

                await tx.CommitAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(color.Name), "A color with this name already exists.");
                return View("ColorForm", color);
            }

            TempData["Success"] = $"Color '{color.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/Colors/ToggleActive/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var color = await _context.ColorMasters.FindAsync(id);
            if (color is null) return NotFound();

            color.IsActive = !color.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Color '{color.Name}' is now {(color.IsActive ? "active" : "inactive")}.";
            return RedirectToAction(nameof(Index));
        }

        // Trims input, tidies the hex code, and checks name + hex rules.
        private async Task NormalizeAndValidateAsync(ColorMaster color, int excludeId)
        {
            color.Name = (color.Name ?? string.Empty).Trim();

            string? hex = string.IsNullOrWhiteSpace(color.HexCode) ? null : color.HexCode.Trim();
            if (hex != null && !hex.StartsWith('#')) hex = "#" + hex;
            color.HexCode = hex?.ToUpperInvariant();

            // Binding validated the raw text; re-check the tidied value ourselves.
            ModelState.Remove(nameof(ColorMaster.HexCode));
            if (color.HexCode is null)
                ModelState.AddModelError(nameof(ColorMaster.HexCode), "Please choose a color or enter a hex code.");
            else if (!HexPattern.IsMatch(color.HexCode))
                ModelState.AddModelError(nameof(ColorMaster.HexCode), "Use a hex color like #1E4FA3.");

            if (color.Name.Length > 0)
            {
                string lower = color.Name.ToLower();
                bool exists = await _context.ColorMasters
                    .AnyAsync(c => c.Name.ToLower() == lower && c.Id != excludeId);

                if (exists)
                    ModelState.AddModelError(nameof(ColorMaster.Name), $"A color named '{color.Name}' already exists.");
            }
        }
    }
}