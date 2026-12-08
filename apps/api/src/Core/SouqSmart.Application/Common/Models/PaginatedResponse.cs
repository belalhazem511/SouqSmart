namespace SouqSmart.Application.Common.Models;

public class PaginatedResponse<TEntity>
{
    public PaginatedResponse(int pageIndex, int pageSize, int totalCount, IEnumerable<TEntity> data)
    {
        PageIndex = pageIndex;
        PageSize = pageSize;
        TotalCount = totalCount;
        Data = data;
    }

    public int PageIndex { get; }

    public int PageSize { get; }

    public int TotalCount { get; }

    public int TotalPages => PageSize == 0 ? 0 : (int)Math.Ceiling((double)TotalCount / PageSize);

    public IEnumerable<TEntity> Data { get; }
}
