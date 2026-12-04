using Shop.Data.Entities;

namespace Shop.Business.Interfaces;

public interface IShippingCalculator
{
    decimal CostFor(Address address, decimal amount);
}
