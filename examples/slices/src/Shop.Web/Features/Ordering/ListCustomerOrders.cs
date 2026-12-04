using Shop.Web.Data;

namespace Shop.Web.Features.Ordering;

public static class ListCustomerOrdersEndpoint
{
    public static void MapListCustomerOrders(this IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{customerId:int}/orders", (int customerId, ListCustomerOrdersHandler handler) => handler.Handle(customerId));
}

public record CustomerOrder(int Id, DateTime PlacedAt, string Status, decimal Total);

public class ListCustomerOrdersHandler
{
    readonly ShopStore store;

    public ListCustomerOrdersHandler(ShopStore store)
    {
        this.store = store;
    }

    public IResult Handle(int customerId)
    {
        if (!store.Customers.ContainsKey(customerId)) return Results.NotFound($"Customer {customerId} was not found.");
        return Results.Ok(store.Orders.Values
            .Where(o => o.CustomerId == customerId)
            .OrderByDescending(o => o.PlacedAt)
            .Select(o => new CustomerOrder(o.Id, o.PlacedAt, o.Status.ToString(), o.Total))
            .ToList());
    }
}
