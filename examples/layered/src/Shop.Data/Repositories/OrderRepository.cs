using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public class OrderRepository : IOrderRepository
{
    readonly ShopStore store;

    public OrderRepository(ShopStore store)
    {
        this.store = store;
    }

    public Order? Find(int id) => store.Orders.GetValueOrDefault(id);

    public IReadOnlyList<Order> All() => store.Orders.Values.OrderBy(o => o.Id).ToList();

    public void Add(Order item)
    {
        item.Id = store.NextId();
        store.Orders[item.Id] = item;
    }

    public void Update(Order item) => store.Orders[item.Id] = item;

    public void Remove(int id) => store.Orders.Remove(id);

    public IReadOnlyList<Order> ForCustomer(int customerId) =>
        store.Orders.Values.Where(o => o.CustomerId == customerId).OrderByDescending(o => o.PlacedAt).ToList();

    public IReadOnlyList<Order> OpenOrdersWithProduct(int productId) =>
        store.Orders.Values.Where(o => o.Status == OrderStatus.Placed && o.Lines.Any(l => l.ProductId == productId)).ToList();

    public IReadOnlyList<Order> CustomersOrdersWithProduct(int productId) =>
        store.Orders.Values.Where(o => o.Lines.Any(l => l.ProductId == productId)).ToList();

    public IReadOnlyList<Order> PlacedBefore(DateTime moment) =>
        store.Orders.Values.Where(o => o.Status == OrderStatus.Placed && o.PlacedAt < moment).ToList();
}
