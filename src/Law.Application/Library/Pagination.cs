using Law.Application.Validation;

namespace Law.Application.Library;

public sealed record Pagination
{
    public const int DefaultPage = 1;
    public const int DefaultPageSize = 20;
    public const int MaxPageSize = 100;

    public int Page { get; }
    public int PageSize { get; }
    public int Offset { get; }

    public static ValidationFailure? TryCreate(int page, int pageSize, out Pagination? pagination)
    {
        pagination = null;
        if (page < 1)
            return new("page", ValidationError.PageMinimum);
        if (pageSize is < 1 or > MaxPageSize)
            return new("pageSize", ValidationError.PageSize, MaxPageSize);
        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
            return new("page", ValidationError.PageMaximum);
        pagination = new Pagination(page, pageSize, (int)offset);
        return null;
    }

    private Pagination(int page, int pageSize, int offset)
    {
        Page = page;
        PageSize = pageSize;
        Offset = offset;
    }
}
