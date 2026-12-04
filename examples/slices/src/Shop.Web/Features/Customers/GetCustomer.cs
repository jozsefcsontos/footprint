using Shop.Web.Data;

namespace Shop.Web.Features.Customers;

public static class GetCustomerEndpoint
{
    public static void MapGetCustomer(this IEndpointRouteBuilder app) =>
        app.MapGet("/customers/{id:int}", (int id, GetCustomerHandler handler) => handler.Handle(id));
}

public class GetCustomerHandler
{
    readonly ShopStore store;

    public GetCustomerHandler(ShopStore store)
    {
        this.store = store;
    }

    public IResult Handle(int id) =>
        store.Customers.TryGetValue(id, out var customer)
            ? Results.Ok(CustomerDetails.For(customer, store))
            : Results.NotFound($"Customer {id} was not found.");
}
