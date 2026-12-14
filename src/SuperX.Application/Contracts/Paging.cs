namespace SuperX.Application.Contracts;

/// <summary>One page of results plus what the client needs to render a pager.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public const int MaxPageSize = 100;

    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);
}

public static class PagingExtensions
{
    /// <summary>
    /// Pages an in-memory sequence. Page and size are clamped to sane values instead of failing.
    /// In PR 3 paging moves into the database query (Skip/Take translated to SQL).
    /// </summary>
    public static PagedResult<T> ToPagedResult<T>(this IEnumerable<T> source, int page, int pageSize)
    {
        var size = Math.Clamp(pageSize, 1, PagedResult<T>.MaxPageSize);
        var current = Math.Max(page, 1);
        var all = source as IReadOnlyCollection<T> ?? [.. source];

        return new PagedResult<T>([.. all.Skip((current - 1) * size).Take(size)], current, size, all.Count);
    }
}
