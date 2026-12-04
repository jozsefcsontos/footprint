using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public interface IOrderRepository : IRepository<Order>
{
    IReadOnlyList<Order> ForCustomer(int customerId);
    IReadOnlyList<Order> OpenOrdersWithProduct(int productId);
    IReadOnlyList<Order> CustomersOrdersWithProduct(int productId);
    IReadOnlyList<Order> PlacedBefore(DateTime moment);
}
