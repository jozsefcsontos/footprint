using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Ordering;

public static class CancelOrderEndpoint
{
    public static void MapCancelOrder(this IEndpointRouteBuilder app) =>
        app.MapPost("/orders/{id:int}/cancel", (int id, CancelOrderRequest request, CancelOrderHandler handler) => handler.Handle(id, request));
}

public record CancelOrderRequest(string Reason);

public class CancelOrderHandler
{
    readonly ShopStore store;
    readonly Stock stock;
    readonly AuditLog audit;
    readonly IEmailSender email;
    readonly IClock clock;

    public CancelOrderHandler(ShopStore store, Stock stock, AuditLog audit, IEmailSender email, IClock clock)
    {
        this.store = store;
        this.stock = stock;
        this.audit = audit;
        this.email = email;
        this.clock = clock;
    }

    public IResult Handle(int id, CancelOrderRequest request)
    {
        if (!store.Orders.TryGetValue(id, out var order)) return Results.NotFound($"Order {id} was not found.");
        if (order.Status != OrderStatus.Placed) return Results.Conflict($"Order {id} is {order.Status} and cannot be cancelled.");
        if (string.IsNullOrWhiteSpace(request.Reason)) return Results.BadRequest("Give a reason for the cancellation.");
        Cancel(order, request.Reason.Trim());
        return Results.NoContent();
    }

    // also used by the abandoned orders job
    public void Cancel(Order order, string reason)
    {
        stock.Release(order.Lines);
        order.Status = OrderStatus.Cancelled;
        order.CancelledAt = clock.Now;
        order.CancelReason = reason;
        audit.Record("Order", order.Id, "cancelled", reason);
        if (store.Customers.TryGetValue(order.CustomerId, out var customer))
            email.Send(customer.Email, $"Order {order.Id} was cancelled",
                $"Hello {customer.Name},\n\nOrder {order.Id} was cancelled on {clock.Now:d}: {reason}.\nYou have not been charged.");
    }
}
