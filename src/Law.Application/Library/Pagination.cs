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

    public Pagination(int page, int pageSize)
    {
        if (page < 1)
            throw new RequestValidationException("page", "Номер страницы должен быть не меньше 1.");

        if (pageSize < 1 || pageSize > MaxPageSize)
            throw new RequestValidationException("pageSize", $"Размер страницы должен быть от 1 до {MaxPageSize}.");

        var offset = ((long)page - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new RequestValidationException("page", "Номер страницы слишком велик.");

        Page = page;
        PageSize = pageSize;
        Offset = (int)offset;
    }
}
