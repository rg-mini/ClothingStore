using ClothingStore.Data;
using ClothingStore.Extensions;
using ClothingStore.Models;
using ClothingStore.Services.Pagination;
using ClothingStore.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClothingStore.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = "Admin")]
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IPaginationService _pagination;

        public OrdersController(ApplicationDbContext context, IPaginationService pagination)
        {
            _context = context;
            _pagination = pagination;
        }

        private IQueryable<Order> BuildQuery()
        {
            return _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderItems)
                .OrderByDescending(o => o.OrderDate);
        }

        // GET: Admin/Orders
        public async Task<IActionResult> Index()
        {
            var query = BuildQuery();
            var result = await _pagination.PaginateAsync(query, page: 1, requestedPageSize: null);

            string itemsHtml = await this.RenderPartialToStringAsync("_OrderRows", result.Items);

            ViewBag.InfiniteScroll = new InfiniteScrollViewModel
            {
                LoadMoreUrl = Url.Action(nameof(LoadMore)) ?? string.Empty,
                HasMore = result.HasMore,
                ItemsHtml = itemsHtml
            };

            return View();
        }

        // GET: Admin/Orders/LoadMore?page=2
        public async Task<IActionResult> LoadMore(int page)
        {
            var query = BuildQuery();
            var result = await _pagination.PaginateAsync(query, page, requestedPageSize: null);

            Response.Headers["X-Has-More"] = result.HasMore.ToString().ToLower();

            return PartialView("_OrderRows", result.Items);
        }

        // GET: Admin/Orders/Details/5
        public async Task<IActionResult> Details(int id)
        {
            var order = await _context.Orders
                .Include(o => o.User)
                .Include(o => o.OrderItems)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order is null) return NotFound();
            return View(order);
        }

        // POST: Admin/Orders/UpdateStatus
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int orderId, OrderStatus status)
        {
            var order = await _context.Orders.FindAsync(orderId);
            if (order is null) return NotFound();

            order.Status = status;
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Order #{orderId} updated to {status}.";
            //return RedirectToAction(nameof(Details), new { id = orderId });
            return RedirectToAction(nameof(Index));
        }
    }
}