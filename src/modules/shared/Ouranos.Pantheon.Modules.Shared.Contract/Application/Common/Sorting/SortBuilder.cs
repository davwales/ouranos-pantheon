using System.Linq.Expressions;

namespace Ouranos.Pantheon.Modules.Shared.Contract.Application.Common.Sorting;

public sealed class SortBuilder<T>
{
    private readonly Dictionary<
        string,
        Func<IQueryable<T>, SortDirection, IOrderedQueryable<T>>
    > _map = new(StringComparer.OrdinalIgnoreCase);

    private Func<IQueryable<T>, IOrderedQueryable<T>>? _default;

    private Func<IOrderedQueryable<T>, IOrderedQueryable<T>>? _tieBreaker;

    public SortBuilder<T> On<TKey>(string field, Expression<Func<T, TKey>> keySelector)
    {
        _map[field] = (q, sortDirection) => Sort(q, keySelector, sortDirection);
        return this;
    }

    public SortBuilder<T> Default<TKey>(
        Expression<Func<T, TKey>> keySelector,
        SortDirection sortDirection = SortDirection.Desc
    )
    {
        _default = q => Sort(q, keySelector, sortDirection);
        return this;
    }

    /// <summary>
    /// Orders rows with equal sort values by a unique key, so that they are not repeated or
    /// skipped between pages.
    /// </summary>
    public SortBuilder<T> ThenBy<TKey>(Expression<Func<T, TKey>> keySelector)
    {
        _tieBreaker = q => q.ThenBy(keySelector);
        return this;
    }

    internal IQueryable<T> Apply(IQueryable<T> query, string? field, string? direction)
    {
        var sorted = string.IsNullOrEmpty(field)
            ? _default?.Invoke(query)
            : SortByField(query, field, direction);

        return sorted is null ? query : _tieBreaker?.Invoke(sorted) ?? sorted;
    }

    private IOrderedQueryable<T> SortByField(IQueryable<T> query, string field, string? direction)
    {
        if (!_map.TryGetValue(field, out var apply))
        {
            throw new BadRequestException(
                $"Cannot sort by '{field}'. Sortable fields: {string.Join(", ", _map.Keys)}."
            );
        }

        if (!Enum.TryParse<SortDirection>(direction, true, out var sortDirection))
        {
            throw new BadRequestException(
                $"Invalid sort direction '{direction}'. Use 'asc' or 'desc'."
            );
        }

        return apply(query, sortDirection);
    }

    private static IOrderedQueryable<T> Sort<TKey>(
        IQueryable<T> query,
        Expression<Func<T, TKey>> keySelector,
        SortDirection sortDirection = SortDirection.Desc
    )
    {
        return sortDirection switch
        {
            SortDirection.Asc => query.OrderBy(keySelector),
            SortDirection.Desc => query.OrderByDescending(keySelector),
            _ => throw new ArgumentException("Invalid sort direction", nameof(sortDirection)),
        };
    }
}
