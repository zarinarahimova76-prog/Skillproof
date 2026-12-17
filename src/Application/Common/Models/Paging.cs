using Microsoft.EntityFrameworkCore;

namespace SkillProof.Application.Common.Models;

public record PagedQuery
{
    public const int MaxPageSize = 100;
    private int _page = 1;
    private int _pageSize = 20;

    public int Page { get => _page; init => _page = value < 1 ? 1 : value; }
    public int PageSize { get => _pageSize; init => _pageSize = value < 1 ? 20 : Math.Min(value, MaxPageSize); }
    /// <summary>Имя поля сортировки (регистр не важен). Допустимые значения зависят от endpoint.</summary>
    public string? SortBy { get; init; }
    public bool Descending { get; init; }
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
    public bool HasNext => Page < TotalPages;
    public bool HasPrevious => Page > 1;
}

public static class QueryableExtensions
{
    public static async Task<PagedResult<T>> ToPagedAsync<T>(
        this IQueryable<T> query, PagedQuery paging, CancellationToken ct = default)
    {
        var total = await query.CountAsync(ct);
        var items = await query.Skip((paging.Page - 1) * paging.PageSize).Take(paging.PageSize).ToListAsync(ct);
        return new PagedResult<T>(items, paging.Page, paging.PageSize, total);
    }

    public static async Task<PagedResult<TOut>> ToPagedAsync<TIn, TOut>(
        this IQueryable<TIn> query, PagedQuery paging, Func<TIn, TOut> map, CancellationToken ct = default)
    {
        var page = await query.ToPagedAsync(paging, ct);
        return new PagedResult<TOut>(page.Items.Select(map).ToList(), page.Page, page.PageSize, page.TotalCount);
    }
}
