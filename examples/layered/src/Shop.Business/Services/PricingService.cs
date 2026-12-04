using Shop.Business.Interfaces;
using Shop.Data.Entities;

namespace Shop.Business.Services;

public class PricingService : IPricingService
{
    public decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    public decimal Subtotal(IEnumerable<OrderLine> lines) => Round(lines.Sum(l => l.UnitPrice * l.Quantity));

    // a drop of more than 20% is worth telling earlier buyers about
    public bool IsBigDrop(decimal oldPrice, decimal newPrice) => newPrice < oldPrice * 0.8m;
}
