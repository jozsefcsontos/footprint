using Microsoft.EntityFrameworkCore;

namespace Vendor;

// Stands in for a package: a message bus and a generic repository base class that saves on every call.
public interface IBus
{
    Task Send(object message);
}

public interface IRepositoryBase<T> where T : class
{
    Task<T> AddAsync(T entity);
    Task UpdateAsync(T entity);
    Task DeleteAsync(T entity);
    Task<List<T>> ListAsync();
}

public abstract class RepositoryBase<T>(DbContext db) : IRepositoryBase<T> where T : class
{
    public async Task<T> AddAsync(T entity) { db.Set<T>().Add(entity); await db.SaveChangesAsync(); return entity; }
    public async Task UpdateAsync(T entity) { db.Set<T>().Update(entity); await db.SaveChangesAsync(); }
    public async Task DeleteAsync(T entity) { db.Set<T>().Remove(entity); await db.SaveChangesAsync(); }
    public Task<List<T>> ListAsync() => db.Set<T>().ToListAsync();
}
