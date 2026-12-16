namespace SuperX.Application.Contracts;

/// <summary>One page of results plus what the client needs to render a pager.</summary>
public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount)
{
    public int TotalPages => TotalCount == 0 ? 0 : (int)Math.Ceiling(TotalCount / (double)PageSize);

    public PagedResult<TResult> Map<TResult>(Func<T, TResult> map) =>
        new([.. Items.Select(map)], Page, PageSize, TotalCount);
}

public static class Paging
{
    public const int MaxPageSize = 100;

    /// <summary>Clamps the page and its size to sane values instead of failing.</summary>
    public static (int Page, int PageSize) Normalize(int page, int pageSize) =>
        (Math.Max(page, 1), Math.Clamp(pageSize, 1, MaxPageSize));
}
