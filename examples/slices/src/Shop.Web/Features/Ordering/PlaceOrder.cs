using System.Text;
using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Ordering;

public static class PlaceOrderEndpoint
{
    public static void MapPlaceOrder(this IEndpointRouteBuilder app) =>
        app.MapPost("/orders", (PlaceOrderRequest request, PlaceOrderHandler handler) => handler.Handle(request));
}

public record PlaceOrderRequest(int CustomerId, List<PlaceOrderLine> Lines, string? CouponCode);
public record PlaceOrderLine(int ProductId, int Quantity);
public record PlaceOrderResult(int OrderId, decimal Total);

public class PlaceOrderHandler
{
    readonly ShopStore store;
    readonly Stock stock;
    readonly AuditLog audit;
    readonly IEmailSender email;
    readonly IClock clock;

    public PlaceOrderHandler(ShopStore store, Stock stock, AuditLog audit, IEmailSender email, IClock clock)
    {
        this.store = store;
        this.stock = stock;
        this.audit = audit;
        this.email = email;
        this.clock = clock;
    }

    public IResult Handle(PlaceOrderRequest request)
    {
        if (!store.Customers.TryGetValue(request.CustomerId, out var customer)) return Results.NotFound($"Customer {request.CustomerId} was not found.");
        if (request.Lines == null || request.Lines.Count == 0) return Results.BadRequest("An order needs at least one line.");

        var lines = new List<OrderLine>();
        foreach (var requested in request.Lines)
        {
            if (requested.Quantity <= 0) return Results.BadRequest("Quantities must be more than zero.");
            if (!store.Products.TryGetValue(requested.ProductId, out var product)) return Results.NotFound($"Product {requested.ProductId} was not found.");
            if (product.Discontinued) return Results.Conflict($"{product.Name} is discontinued.");
            if (product.Stock < requested.Quantity) return Results.Conflict($"Only {product.Stock} of {product.Name} in stock.");
            lines.Add(new OrderLine { ProductId = product.Id, ProductName = product.Name, Quantity = requested.Quantity, UnitPrice = product.Price });
        }

        var subtotal = Money.Round(lines.Sum(l => l.UnitPrice * l.Quantity));
        var discount = Discount(customer, subtotal, request.CouponCode);
        var shippingCost = Shipping(customer.Address, subtotal - discount);
        var order = new Order
        {
            Id = store.NextId(),
            CustomerId = customer.Id,
            Status = OrderStatus.Placed,
            Lines = lines,
            ShippingAddress = customer.Address,
            Subtotal = subtotal,
            Discount = discount,
            ShippingCost = shippingCost,
            Total = Money.Round(subtotal - discount + shippingCost),
            PlacedAt = clock.Now
        };

        stock.Reserve(lines);
        store.Orders[order.Id] = order;
        audit.Record("Order", order.Id, "placed", $"{lines.Count} line(s), total {order.Total}");
        email.Send(customer.Email, $"Order {order.Id} confirmed", Confirmation(customer, order));
        return Results.Created($"/orders/{order.Id}", new PlaceOrderResult(order.Id, order.Total));
    }

    // WELCOME10 gives 10% off a first order; five shipped orders give 5% off every order; the better one applies
    decimal Discount(Customer customer, decimal subtotal, string? couponCode)
    {
        var previous = store.Orders.Values.Where(o => o.CustomerId == customer.Id).ToList();
        decimal rate = 0;
        if (string.Equals(couponCode, "WELCOME10", StringComparison.OrdinalIgnoreCase) && previous.Count == 0) rate = 0.10m;
        if (previous.Count(o => o.Status == OrderStatus.Shipped) >= 5) rate = Math.Max(rate, 0.05m);
        return Money.Round(subtotal * rate);
    }

    // free from 100; otherwise a flat rate, lower at home
    static decimal Shipping(Address address, decimal amount) =>
        amount >= 100m ? 0m : address.Country == "NL" ? 4.95m : 9.95m;

    static string Confirmation(Customer customer, Order order)
    {
        var body = new StringBuilder($"Hello {customer.Name},\n\nThank you for order {order.Id}:\n\n");
        foreach (var line in order.Lines)
            body.AppendLine($"  {line.Quantity} x {line.ProductName} at {line.UnitPrice:0.00}");
        body.AppendLine();
        if (order.Discount > 0) body.AppendLine($"Discount: -{order.Discount:0.00}");
        body.AppendLine($"Shipping: {order.ShippingCost:0.00}");
        body.AppendLine($"Total: {order.Total:0.00}");
        body.AppendLine($"\nWe ship to {order.ShippingAddress}.");
        return body.ToString();
    }
}
