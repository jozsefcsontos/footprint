using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Customers;

public static class RegisterCustomerEndpoint
{
    public static void MapRegisterCustomer(this IEndpointRouteBuilder app) =>
        app.MapPost("/customers", (RegisterCustomerRequest request, RegisterCustomerHandler handler) => handler.Handle(request));
}

public record RegisterCustomerRequest(string Name, string Email, AddressInput Address);

public class RegisterCustomerHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;
    readonly IEmailSender email;
    readonly IClock clock;

    public RegisterCustomerHandler(ShopStore store, AuditLog audit, IEmailSender email, IClock clock)
    {
        this.store = store;
        this.audit = audit;
        this.email = email;
        this.clock = clock;
    }

    public IResult Handle(RegisterCustomerRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        var address = request.Email?.Trim() ?? "";
        if (name.Length == 0) return Results.BadRequest("A customer needs a name.");
        if (!address.Contains('@')) return Results.BadRequest("The e-mail address is not valid.");
        if (request.Address is not { IsValid: true }) return Results.BadRequest(AddressInput.Problem);
        if (store.Customers.Values.Any(c => string.Equals(c.Email, address, StringComparison.OrdinalIgnoreCase)))
            return Results.Conflict($"{address} is registered already.");

        var customer = new Customer { Id = store.NextId(), Name = name, Email = address, Address = request.Address.ToAddress(), RegisteredAt = clock.Now };
        store.Customers[customer.Id] = customer;
        audit.Record("Customer", customer.Id, "registered", address);
        email.Send(customer.Email, "Welcome to the shop",
            $"Hello {customer.Name},\n\nThank you for registering. Use the code WELCOME10 for 10% off your first order.");
        return Results.Created($"/customers/{customer.Id}", CustomerDetails.For(customer, store));
    }
}
