using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public class ProductRepository : IProductRepository
{
    readonly ShopStore store;

    public ProductRepository(ShopStore store)
    {
        this.store = store;
    }

    public Product? Find(int id) => store.Products.GetValueOrDefault(id);

    public IReadOnlyList<Product> All() => store.Products.Values.OrderBy(p => p.Id).ToList();

    public void Add(Product item)
    {
        item.Id = store.NextId();
        store.Products[item.Id] = item;
    }

    public void Update(Product item) => store.Products[item.Id] = item;

    public void Remove(int id) => store.Products.Remove(id);

    public IReadOnlyList<Product> Search(string? text, bool includeDiscontinued) =>
        store.Products.Values
            .Where(p => includeDiscontinued || !p.Discontinued)
            .Where(p => string.IsNullOrWhiteSpace(text) || p.Name.Contains(text, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Name)
            .ToList();

    public Product? FindByName(string name) =>
        store.Products.Values.FirstOrDefault(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase));
}
