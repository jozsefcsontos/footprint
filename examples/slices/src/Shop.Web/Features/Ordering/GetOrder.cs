using Shop.Web.Data;

namespace Shop.Web.Features.Ordering;

public static class GetOrderEndpoint
{
    public static void MapGetOrder(this IEndpointRouteBuilder app) =>
        app.MapGet("/orders/{id:int}", (int id, GetOrderHandler handler) => handler.Handle(id));
}

public record OrderDetails(int Id, int CustomerId, string Status, List<OrderDetailsLine> Lines, string ShippingAddress,
    decimal Subtotal, decimal Discount, decimal ShippingCost, decimal Total, DateTime PlacedAt, DateTime? ShippedAt, string? TrackingCode);
public record OrderDetailsLine(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);

public class GetOrderHandler
{
    readonly ShopStore store;

    public GetOrderHandler(ShopStore store)
    {
        this.store = store;
    }

    public IResult Handle(int id)
    {
        if (!store.Orders.TryGetValue(id, out var o)) return Results.NotFound($"Order {id} was not found.");
        return Results.Ok(new OrderDetails(o.Id, o.CustomerId, o.Status.ToString(),
            o.Lines.Select(l => new OrderDetailsLine(l.ProductId, l.ProductName, l.Quantity, l.UnitPrice, l.UnitPrice * l.Quantity)).ToList(),
            o.ShippingAddress.ToString(), o.Subtotal, o.Discount, o.ShippingCost, o.Total, o.PlacedAt, o.ShippedAt, o.TrackingCode));
    }
}
