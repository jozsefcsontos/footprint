using System.Text;
using Shop.Business.Interfaces;
using Shop.Data.Entities;

namespace Shop.Business.Services;

// every e-mail the shop sends, in one place
public class NotificationService : INotificationService
{
    readonly IEmailSender sender;
    readonly IClock clock;

    public NotificationService(IEmailSender sender, IClock clock)
    {
        this.sender = sender;
        this.clock = clock;
    }

    public void CustomerWelcome(Customer customer) =>
        sender.Send(customer.Email, "Welcome to the shop",
            $"Hello {customer.Name},\n\nThank you for registering. Use the code WELCOME10 for 10% off your first order.");

    public void AddressChanged(Customer customer) =>
        sender.Send(customer.Email, "Your address was changed",
            $"Hello {customer.Name},\n\nWe will ship to {Format(customer.Address)} from now on, including orders that have not shipped yet.");

    public void OrderPlaced(Customer customer, Order order)
    {
        var body = new StringBuilder($"Hello {customer.Name},\n\nThank you for order {order.Id}:\n\n");
        foreach (var line in order.Lines)
            body.AppendLine($"  {line.Quantity} x {line.ProductName} at {line.UnitPrice:0.00}");
        body.AppendLine();
        if (order.Discount > 0) body.AppendLine($"Discount: -{order.Discount:0.00}");
        body.AppendLine($"Shipping: {order.ShippingCost:0.00}");
        body.AppendLine($"Total: {order.Total:0.00}");
        body.AppendLine($"\nWe ship to {Format(order.ShippingAddress)}.");
        sender.Send(customer.Email, $"Order {order.Id} confirmed", body.ToString());
    }

    public void OrderShipped(Customer customer, Order order) =>
        sender.Send(customer.Email, $"Order {order.Id} is on its way",
            $"Hello {customer.Name},\n\nOrder {order.Id} shipped on {order.ShippedAt:d}. Track it with {order.TrackingCode}.");

    public void OrderCancelled(Customer customer, Order order) =>
        sender.Send(customer.Email, $"Order {order.Id} was cancelled",
            $"Hello {customer.Name},\n\nOrder {order.Id} was cancelled on {clock.Now:d}: {order.CancelReason}.\nYou have not been charged.");

    public void PriceDropped(Customer customer, Product product, decimal oldPrice) =>
        sender.Send(customer.Email, $"{product.Name} is now cheaper",
            $"Hello {customer.Name},\n\n{product.Name}, which you ordered before, now costs {product.Price:0.00} instead of {oldPrice:0.00}.");

    static string Format(Address a) => $"{a.Street}, {a.PostalCode} {a.City}, {a.Country}";
}
