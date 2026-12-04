using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Customers;

public static class ChangeCustomerAddressEndpoint
{
    public static void MapChangeCustomerAddress(this IEndpointRouteBuilder app) =>
        app.MapPut("/customers/{id:int}/address", (int id, ChangeCustomerAddressRequest request, ChangeCustomerAddressHandler handler) =>
            handler.Handle(id, request));
}

public record ChangeCustomerAddressRequest(AddressInput Address);

public class ChangeCustomerAddressHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;
    readonly IEmailSender email;

    public ChangeCustomerAddressHandler(ShopStore store, AuditLog audit, IEmailSender email)
    {
        this.store = store;
        this.audit = audit;
        this.email = email;
    }

    public IResult Handle(int id, ChangeCustomerAddressRequest request)
    {
        if (!store.Customers.TryGetValue(id, out var customer)) return Results.NotFound($"Customer {id} was not found.");
        if (request.Address is not { IsValid: true }) return Results.BadRequest(AddressInput.Problem);
        customer.Address = request.Address.ToAddress();

        // orders that have not shipped yet go to the new address
        var open = store.Orders.Values.Where(o => o.CustomerId == id && o.Status == OrderStatus.Placed).ToList();
        foreach (var order in open) order.ShippingAddress = customer.Address;

        audit.Record("Customer", customer.Id, "address changed", $"{open.Count} open order(s) updated");
        email.Send(customer.Email, "Your address was changed",
            $"Hello {customer.Name},\n\nWe will ship to {customer.Address} from now on, including orders that have not shipped yet.");
        return Results.Ok(CustomerDetails.For(customer, store));
    }
}
