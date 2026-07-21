using RideShare.Application.Options;

namespace RideShare.Application.Common;

public static class PaginationHelper
{
    public static (int Page, int PageSize) Normalize(int? page, int? pageSize, PaginationOptions options)
    {
        var p = page is null or < 1 ? 1 : page.Value;
        var size = pageSize is null or < 1 ? options.DefaultPageSize : pageSize.Value;
        if (size > options.MaxPageSize)
        {
            size = options.MaxPageSize;
        }

        return (p, size);
    }
}
