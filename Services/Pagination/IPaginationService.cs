using ClothingStore.Models.Pagination;

namespace ClothingStore.Services.Pagination
{
    public interface IPaginationService
    {
        Task<PagedResult<T>> PaginateAsync<T>(IQueryable<T> query, int page, int? requestedPageSize);
    }
}