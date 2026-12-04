using Shop.Data.Entities;

namespace Shop.Business.Interfaces;

public interface IPricingService
{
    decimal Round(decimal amount);
    decimal Subtotal(IEnumerable<OrderLine> lines);
    bool IsBigDrop(decimal oldPrice, decimal newPrice);
}
