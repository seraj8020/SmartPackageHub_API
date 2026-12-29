using System.Linq.Expressions;
using SmartPackageHub.Applications.Abstractions.Repositories;
using SmartPackageHub.Domains.Abstractions.Entities;

namespace HubManagement.Application.UnitTests;

internal sealed class InMemoryRepository<T> : IRepository<T>
    where T : EntityBase
{
    private readonly List<T> _items = [];

    public IReadOnlyList<T> Items => _items;

    public void Seed(T entity) => _items.Add(entity);

    public IQueryable<T> GetAll(bool noTracking = true) => _items.AsQueryable();

    public Task<T?> GetByIdAsync(Guid id) => Task.FromResult(_items.FirstOrDefault(item => item.Id == id));

    public void Insert(T entity) => _items.Add(entity);

    public void Insert(IReadOnlyList<T> entities) => _items.AddRange(entities);

    public void Delete(T entity) => _items.Remove(entity);

    public void Remove(IEnumerable<T> entitiesToRemove)
    {
        foreach (var entity in entitiesToRemove.ToList())
            _items.Remove(entity);
    }

    public Task<T?> FirstOrDefaultAsync(Expression<Func<T, bool>>? predicate = null)
    {
        var query = predicate is null ? _items : _items.Where(predicate.Compile());
        return Task.FromResult(query.FirstOrDefault());
    }

    public Task<IReadOnlyList<T>> ListAsync(
        Expression<Func<T, bool>>? predicate = null,
        bool noTracking = false,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<T> rows = predicate is null ? _items.ToList() : _items.Where(predicate.Compile()).ToList();
        return Task.FromResult(rows);
    }

    public void Update(T item)
    {
        if (!_items.Contains(item))
            _items.Add(item);
    }

    public IQueryable<T> FetchMulti(Expression<Func<T, bool>>? predicate = null, bool noTracking = false) =>
        predicate is null ? _items.AsQueryable() : _items.AsQueryable().Where(predicate);

    public Task<int> ExecuteUpdatePropertyAsync<TProperty>(
        Expression<Func<T, bool>> predicate,
        Expression<Func<T, TProperty>> propertyExpression,
        TProperty value,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(0);

    public Task ReloadAsync(T entity, CancellationToken cancellationToken = default)
    {
        _ = entity;
        _ = cancellationToken;
        return Task.CompletedTask;
    }
}
