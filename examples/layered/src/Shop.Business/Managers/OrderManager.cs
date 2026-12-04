using Shop.Business.Dtos;
using Shop.Business.Interfaces;
using Shop.Data.Entities;
using Shop.Data.Repositories;

namespace Shop.Business.Managers;

public class OrderManager : IOrderManager
{
    readonly IOrderRepository orders;
    readonly IProductRepository products;
    readonly ICustomerRepository customers;
    readonly IPricingService pricing;
    readonly IDiscountService discounts;
    readonly IInventoryService inventory;
    readonly IShippingCalculator shipping;
    readonly INotificationService notifications;
    readonly IAuditLog audit;
    readonly IClock clock;

    public OrderManager(IOrderRepository orders, IProductRepository products, ICustomerRepository customers,
        IPricingService pricing, IDiscountService discounts, IInventoryService inventory, IShippingCalculator shipping,
        INotificationService notifications, IAuditLog audit, IClock clock)
    {
        this.orders = orders;
        this.products = products;
        this.customers = customers;
        this.pricing = pricing;
        this.discounts = discounts;
        this.inventory = inventory;
        this.shipping = shipping;
        this.notifications = notifications;
        this.audit = audit;
        this.clock = clock;
    }

    public PlaceOrderResult Place(PlaceOrderRequest request)
    {
        var customer = customers.Find(request.CustomerId) ?? throw BusinessException.NotFound("Customer", request.CustomerId);
        if (request.Lines == null || request.Lines.Count == 0) throw BusinessException.Invalid("An order needs at least one line.");

        var lines = new List<OrderLine>();
        foreach (var requested in request.Lines)
        {
            if (requested.Quantity <= 0) throw BusinessException.Invalid("Quantities must be more than zero.");
            var product = products.Find(requested.ProductId) ?? throw BusinessException.NotFound("Product", requested.ProductId);
            inventory.EnsureAvailable(product, requested.Quantity);
            lines.Add(new OrderLine { ProductId = product.Id, ProductName = product.Name, Quantity = requested.Quantity, UnitPrice = product.Price });
        }

        var subtotal = pricing.Subtotal(lines);
        var discount = discounts.DiscountFor(customer, subtotal, request.CouponCode);
        var shippingCost = shipping.CostFor(customer.Address, subtotal - discount);
        var order = new Order
        {
            CustomerId = customer.Id,
            Status = OrderStatus.Placed,
            Lines = lines,
            ShippingAddress = customer.Address,
            Subtotal = subtotal,
            Discount = discount,
            ShippingCost = shippingCost,
            Total = pricing.Round(subtotal - discount + shippingCost),
            PlacedAt = clock.Now
        };

        inventory.Reserve(lines);
        orders.Add(order);
        audit.Record("Order", order.Id, "placed", $"{lines.Count} line(s), total {order.Total}");
        notifications.OrderPlaced(customer, order);
        return new PlaceOrderResult(order.Id, order.Total);
    }

    public void Cancel(int id, string reason)
    {
        var order = Load(id);
        if (order.Status != OrderStatus.Placed) throw BusinessException.Conflict($"Order {id} is {order.Status} and cannot be cancelled.");
        if (string.IsNullOrWhiteSpace(reason)) throw BusinessException.Invalid("Give a reason for the cancellation.");
        CancelOrder(order, reason.Trim());
    }

    public void Ship(int id, string trackingCode)
    {
        var order = Load(id);
        if (order.Status != OrderStatus.Placed) throw BusinessException.Conflict($"Order {id} is {order.Status} and cannot be shipped.");
        if (string.IsNullOrWhiteSpace(trackingCode)) throw BusinessException.Invalid("A shipped order needs a tracking code.");

        order.Status = OrderStatus.Shipped;
        order.ShippedAt = clock.Now;
        order.TrackingCode = trackingCode.Trim();
        orders.Update(order);
        audit.Record("Order", order.Id, "shipped", order.TrackingCode);
        var customer = customers.Find(order.CustomerId);
        if (customer != null) notifications.OrderShipped(customer, order);
    }

    public OrderDto Get(int id) => DtoMapper.ToDto(Load(id));

    public IReadOnlyList<OrderSummaryDto> ForCustomer(int customerId)
    {
        if (customers.Find(customerId) == null) throw BusinessException.NotFound("Customer", customerId);
        return orders.ForCustomer(customerId).Select(DtoMapper.ToSummary).ToList();
    }

    public int CancelAbandoned(TimeSpan olderThan)
    {
        var abandoned = orders.PlacedBefore(clock.Now - olderThan);
        foreach (var order in abandoned)
            CancelOrder(order, $"not shipped within {olderThan.TotalDays:0} days");
        return abandoned.Count;
    }

    void CancelOrder(Order order, string reason)
    {
        inventory.Release(order.Lines);
        order.Status = OrderStatus.Cancelled;
        order.CancelledAt = clock.Now;
        order.CancelReason = reason;
        orders.Update(order);
        audit.Record("Order", order.Id, "cancelled", reason);
        var customer = customers.Find(order.CustomerId);
        if (customer != null) notifications.OrderCancelled(customer, order);
    }

    Order Load(int id) => orders.Find(id) ?? throw BusinessException.NotFound("Order", id);
}
