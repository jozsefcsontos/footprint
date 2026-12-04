using Shop.Web.Domain;

namespace Shop.Web.Data;

// the database: kept in memory so that the example builds and runs without one
public class ShopStore
{
    int nextId;

    public Dictionary<int, Product> Products { get; } = new();
    public Dictionary<int, Customer> Customers { get; } = new();
    public Dictionary<int, Order> Orders { get; } = new();

    public int NextId() => Interlocked.Increment(ref nextId);
}
