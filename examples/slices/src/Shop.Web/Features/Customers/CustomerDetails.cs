using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Customers;

// what the customer slices answer with
public record CustomerDetails(int Id, string Name, string Email, string Address, DateTime RegisteredAt, int Orders, decimal TotalSpent)
{
    public static CustomerDetails For(Customer c, ShopStore store)
    {
        var orders = store.Orders.Values.Where(o => o.CustomerId == c.Id).ToList();
        return new(c.Id, c.Name, c.Email, c.Address.ToString(), c.RegisteredAt, orders.Count,
            orders.Where(o => o.Status == OrderStatus.Shipped).Sum(o => o.Total));
    }
}
