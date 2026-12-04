using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class FabricsController : Controller
    {
        private readonly ApplicationDbContext _context;

        public FabricsController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/Fabrics
        public async Task<IActionResult> Index()
        {
            var fabrics = await _context.FabricMasters.OrderBy(f => f.Name).ToListAsync();

            ViewBag.UsageCounts = await _context.Products
                .Where(p => p.FabricId != null)
                .GroupBy(p => p.FabricId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(fabrics);
        }

        // GET: Admin/Fabrics/Create
        public IActionResult Create() => View("FabricForm", new FabricMaster());

        // POST: Admin/Fabrics/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description,IsActive")] FabricMaster fabric)
        {
            fabric.Name = (fabric.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(fabric.Name, excludeId: 0);

            if (!ModelState.IsValid) return View("FabricForm", fabric);

            _context.FabricMasters.Add(fabric);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(fabric.Name), "A fabric with this name already exists.");
                return View("FabricForm", fabric);
            }

            TempData["Success"] = $"Fabric '{fabric.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Fabrics/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var fabric = await _context.FabricMasters.FindAsync(id);
            if (fabric is null) return NotFound();
            return View("FabricForm", fabric);
        }

        // POST: Admin/Fabrics/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,IsActive")] FabricMaster fabric)
        {
            if (id != fabric.Id) return NotFound();

            var existing = await _context.FabricMasters.FindAsync(id);
            if (existing is null) return NotFound();

            fabric.Name = (fabric.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(fabric.Name, excludeId: id);

            if (!ModelState.IsValid) return View("FabricForm", fabric);

            existing.Name = fabric.Name;
            existing.IsActive = fabric.IsActive;
            existing.Description = fabric.Description;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(fabric.Name), "A fabric with this name already exists.");
                return View("FabricForm", fabric);
            }

            TempData["Success"] = $"Fabric '{fabric.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/Fabrics/ToggleActive/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var fabric = await _context.FabricMasters.FindAsync(id);
            if (fabric is null) return NotFound();

            fabric.IsActive = !fabric.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Fabric '{fabric.Name}' is now {(fabric.IsActive ? "active" : "inactive")}.";
            return RedirectToAction(nameof(Index));
        }

        // Case-insensitive duplicate check (the database index is the final safety net).
        private async Task CheckDuplicateNameAsync(string name, int excludeId)
        {
            if (string.IsNullOrEmpty(name)) return;

            string lower = name.ToLower();
            bool exists = await _context.FabricMasters
                .AnyAsync(f => f.Name.ToLower() == lower && f.Id != excludeId);

            if (exists)
                ModelState.AddModelError(nameof(FabricMaster.Name), $"A fabric named '{name}' already exists.");
        }
    }
}