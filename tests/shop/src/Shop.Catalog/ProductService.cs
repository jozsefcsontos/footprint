using Shop.Data;
using Shop.Shared;

namespace Shop.Catalog;

// primary constructor; the clock is injected but not used by Find, so it counts in C only
public class ProductService(ShopDbContext db, IClock clock) : IProductService
{
    public Product Find(int id)
    {
        db.ChangeTracker.Clear();
        return new Product(id, "Item".Slug());
    }
}
