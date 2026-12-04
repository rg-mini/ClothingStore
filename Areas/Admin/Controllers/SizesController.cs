using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class SizesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public SizesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Admin/Sizes
        public async Task<IActionResult> Index()
        {
            var sizes = await _context.SizeMasters
                .OrderBy(s => s.DisplayOrder).ThenBy(s => s.Name)
                .ToListAsync();

            ViewBag.UsageCounts = await _context.ProductVariants
                .Where(v => v.SizeId != null)
                .GroupBy(v => v.SizeId!.Value)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count);

            return View(sizes);
        }

        // GET: Admin/Sizes/Create
        public async Task<IActionResult> Create()
        {
            int nextOrder = Math.Min((await _context.SizeMasters.MaxAsync(s => (int?)s.DisplayOrder) ?? 0) + 10, 1000);
            return View("SizeForm", new SizeMaster { DisplayOrder = nextOrder });
        }

        // POST: Admin/Sizes/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,DisplayOrder,IsActive")] SizeMaster size)
        {
            size.Name = (size.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(size.Name, excludeId: 0);

            if (!ModelState.IsValid) return View("SizeForm", size);

            _context.SizeMasters.Add(size);
            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Two admins adding the same name at once: the unique index catches it.
                ModelState.AddModelError(nameof(size.Name), "A size with this name already exists.");
                return View("SizeForm", size);
            }

            TempData["Success"] = $"Size '{size.Name}' added.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Sizes/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var size = await _context.SizeMasters.FindAsync(id);
            if (size is null) return NotFound();
            return View("SizeForm", size);
        }

        // POST: Admin/Sizes/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,DisplayOrder,IsActive")] SizeMaster size)
        {
            if (id != size.Id) return NotFound();

            var existing = await _context.SizeMasters.FindAsync(id);
            if (existing is null) return NotFound();

            size.Name = (size.Name ?? string.Empty).Trim();
            await CheckDuplicateNameAsync(size.Name, excludeId: id);

            if (!ModelState.IsValid) return View("SizeForm", size);

            bool renamed = existing.Name != size.Name;

            existing.Name = size.Name;
            existing.DisplayOrder = size.DisplayOrder;
            existing.IsActive = size.IsActive;

            try
            {
                await using var tx = await _context.Database.BeginTransactionAsync();
                await _context.SaveChangesAsync();

                if (renamed)
                {
                    // Keep the legacy text column in step with the master name (cart/Color Special read it).
                    string newName = size.Name;
                    await _context.ProductVariants
                        .Where(v => v.SizeId == id)
                        .ExecuteUpdateAsync(s => s.SetProperty(v => v.Size, newName));
                }

                await tx.CommitAsync();
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(size.Name), "A size with this name already exists.");
                return View("SizeForm", size);
            }

            TempData["Success"] = $"Size '{size.Name}' updated.";
            return RedirectToAction(nameof(Index));
        }

        // POST: Admin/Sizes/ToggleActive/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var size = await _context.SizeMasters.FindAsync(id);
            if (size is null) return NotFound();

            size.IsActive = !size.IsActive;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Size '{size.Name}' is now {(size.IsActive ? "active" : "inactive")}.";
            return RedirectToAction(nameof(Index));
        }

        // Case-insensitive duplicate check (the database index is the final safety net).
        private async Task CheckDuplicateNameAsync(string name, int excludeId)
        {
            if (string.IsNullOrEmpty(name)) return;

            string lower = name.ToLower();
            bool exists = await _context.SizeMasters
                .AnyAsync(s => s.Name.ToLower() == lower && s.Id != excludeId);

            if (exists)
                ModelState.AddModelError(nameof(SizeMaster.Name), $"A size named '{name}' already exists.");
        }
    }
}