using Shop.Business.Interfaces;
using Shop.Data.Entities;
using Shop.Data.Repositories;

namespace Shop.Business.Services;

public class DiscountService : IDiscountService
{
    readonly IOrderRepository orders;
    readonly IPricingService pricing;

    public DiscountService(IOrderRepository orders, IPricingService pricing)
    {
        this.orders = orders;
        this.pricing = pricing;
    }

    // WELCOME10 gives 10% off a first order; five shipped orders give 5% off every order; the better one applies
    public decimal DiscountFor(Customer customer, decimal subtotal, string? couponCode)
    {
        var previous = orders.ForCustomer(customer.Id);
        decimal rate = 0;
        if (string.Equals(couponCode, "WELCOME10", StringComparison.OrdinalIgnoreCase) && previous.Count == 0) rate = 0.10m;
        if (previous.Count(o => o.Status == OrderStatus.Shipped) >= 5) rate = Math.Max(rate, 0.05m);
        return pricing.Round(subtotal * rate);
    }
}
