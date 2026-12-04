using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Ordering;

public static class ShipOrderEndpoint
{
    public static void MapShipOrder(this IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{id:int}/ship", (int id, ShipOrderRequest request, ShipOrderHandler handler) => handler.Handle(id, request));
}

public record ShipOrderRequest(string TrackingCode);

public class ShipOrderHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;
    readonly IEmailSender email;
    readonly IClock clock;

    public ShipOrderHandler(ShopStore store, AuditLog audit, IEmailSender email, IClock clock)
    {
        this.store = store;
        this.audit = audit;
        this.email = email;
        this.clock = clock;
    }

    public IResult Handle(int id, ShipOrderRequest request)
    {
        if (!store.Orders.TryGetValue(id, out var order)) return Results.NotFound($"Order {id} was not found.");
        if (order.Status != OrderStatus.Placed) return Results.Conflict($"Order {id} is {order.Status} and cannot be shipped.");
        if (string.IsNullOrWhiteSpace(request.TrackingCode)) return Results.BadRequest("A shipped order needs a tracking code.");

        order.Status = OrderStatus.Shipped;
        order.ShippedAt = clock.Now;
        order.TrackingCode = request.TrackingCode.Trim();
        audit.Record("Order", order.Id, "shipped", order.TrackingCode);
        if (store.Customers.TryGetValue(order.CustomerId, out var customer))
            email.Send(customer.Email, $"Order {order.Id} is on its way",
                $"Hello {customer.Name},\n\nOrder {order.Id} shipped on {order.ShippedAt:d}. Track it with {order.TrackingCode}.");
        return Results.NoContent();
    }
}
