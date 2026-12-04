using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public interface IProductRepository : IRepository<Product>
{
    IReadOnlyList<Product> Search(string? text, bool includeDiscontinued);
    Product? FindByName(string name);
}
