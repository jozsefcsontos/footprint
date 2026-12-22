using Vendor;

namespace Relay;

// The repository methods live in RepositoryBase<T>, in the package.
public interface IRepository<T> : IRepositoryBase<T> where T : class;

public class EfRepository<T>(RelayDbContext db) : RepositoryBase<T>(db), IRepository<T> where T : class;

public class NotesController(IRepository<Note> notes)
{
    public Task Add() => notes.AddAsync(new Note());
    public Task<List<Note>> All() => notes.ListAsync();
    public Task Drop(Note note) => notes.DeleteAsync(note);
}
