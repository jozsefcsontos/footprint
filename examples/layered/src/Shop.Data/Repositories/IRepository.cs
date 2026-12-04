namespace Shop.Data.Repositories;

public interface IRepository<T> where T : class
{
    T? Find(int id);
    IReadOnlyList<T> All();
    void Add(T item);
    void Update(T item);
    void Remove(int id);
}
