using ClothingStore.Models.Pagination;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ClothingStore.Services.Pagination
{
    // Generic, entity-agnostic: works with IQueryable<Product>, IQueryable<Order>, etc.
    // Skip()/Take() are applied to the IQueryable BEFORE execution, so EF Core
    // translates this into SQL: the database only returns the requested batch.
    public class PaginationService : IPaginationService
    {
        private readonly PaginationOptions _options;

        public PaginationService(IOptions<PaginationOptions> options)
        {
            _options = options.Value;
        }

        public async Task<PagedResult<T>> PaginateAsync<T>(IQueryable<T> query, int page, int? requestedPageSize)
        {
            // Never trust client input blindly: clamp to safe bounds.
            if (page < 1) page = 1;

            int pageSize = requestedPageSize ?? _options.DefaultPageSize;
            if (pageSize < 1) pageSize = _options.DefaultPageSize;
            if (pageSize > _options.MaxPageSize) pageSize = _options.MaxPageSize;

            // Ask for one extra row. If it comes back, there is a next page, and no COUNT query is needed.
            var rows = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize + 1)
                .ToListAsync();

            bool hasMore = rows.Count > pageSize;
            if (hasMore) rows.RemoveAt(rows.Count - 1);

            return new PagedResult<T>
            {
                Items = rows,
                Page = page,
                PageSize = pageSize,
                // Not a real total any more; it only has to keep HasMore (Page * PageSize < TotalCount) correct.
                TotalCount = hasMore ? int.MaxValue : (page - 1) * pageSize + rows.Count
            };
        }
    }
}