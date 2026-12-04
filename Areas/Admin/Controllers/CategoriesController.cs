using ClothingStore.Data;
using ClothingStore.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CategoriesController(ApplicationDbContext context)
        {
            _context = context;
        }
        private async Task<List<SelectListItem>> GetParentOptionsAsync(int? editingId = null)
        {
            var all = await _context.Categories.AsNoTracking().ToListAsync();
            var byId = all.ToDictionary(c => c.Id);

            string PathOf(Category c)
            {
                var parts = new List<string> { c.Name };
                var seen = new HashSet<int> { c.Id };
                var cur = c;
                while (cur.ParentCategoryId is int pid && byId.TryGetValue(pid, out var parent) && seen.Add(parent.Id))
                {
                    parts.Insert(0, parent.Name);
                    cur = parent;
                }
                return string.Join(" > ", parts);
            }

            var excluded = new HashSet<int>();
            if (editingId.HasValue)
            {
                var stack = new Stack<int>();
                stack.Push(editingId.Value);
                while (stack.Count > 0)
                {
                    var id = stack.Pop();
                    if (!excluded.Add(id)) continue;
                    foreach (var child in all.Where(c => c.ParentCategoryId == id))
                        stack.Push(child.Id);
                }
            }

            return all
                .Where(c => !excluded.Contains(c.Id))
                .Select(c => new SelectListItem(PathOf(c), c.Id.ToString()))
                .OrderBy(i => i.Text)
                .ToList();
        }
        // GET: Admin/Categories
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .Include(c => c.ParentCategory)
                .OrderBy(c => c.Name)
                .ToListAsync();
            return View(categories);
        }

        // GET: Admin/Categories/Create
        public async Task<IActionResult> Create()
        {
            ViewBag.ParentOptions = await GetParentOptionsAsync();
            return View();
        }
        // POST: Admin/Categories/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Category category)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.ParentOptions = await GetParentOptionsAsync();
                return View(category);
            }

            _context.Categories.Add(category);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Category created.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Categories/Edit/5
        public async Task<IActionResult> Edit(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category is null) return NotFound();
            ViewBag.ParentOptions = await GetParentOptionsAsync(id);
            return View(category);

        }

        // POST: Admin/Categories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Category category)
        {
            if (id != category.Id) return NotFound();

            var options = await GetParentOptionsAsync(id);
            if (category.ParentCategoryId.HasValue &&
                !options.Any(o => o.Value == category.ParentCategoryId.Value.ToString()))
            {
                ModelState.AddModelError(nameof(category.ParentCategoryId),
                    "A category can't be its own parent or sit under one of its own sub-categories.");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.ParentOptions = options;
                return View(category);
            }
            //if (!ModelState.IsValid) return View(category);

            _context.Update(category);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Category updated.";
            return RedirectToAction(nameof(Index));
        }

        // GET: Admin/Categories/Delete/5
        public async Task<IActionResult> Delete(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category is null) return NotFound();

            bool hasChildren = await _context.Categories.AnyAsync(c => c.ParentCategoryId == id);
            if (hasChildren)
            {
                TempData["Error"] = "Cannot delete a category that has sub-categories. Move or delete them first.";
                return RedirectToAction(nameof(Index));
            }
            return View(category);
        }

        // POST: Admin/Categories/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category is not null)
            {
                bool hasProducts = await _context.Products.AnyAsync(p => p.CategoryId == id);
                if (hasProducts)
                {
                    TempData["Error"] = "Cannot delete a category that has products assigned to it.";
                    return RedirectToAction(nameof(Index));
                }

                _context.Categories.Remove(category);
                await _context.SaveChangesAsync();
                TempData["Success"] = "Category deleted.";
            }
            return RedirectToAction(nameof(Index));
        }
    }
}