using Shop.Business.Interfaces;
using Shop.Data.Entities;

namespace Shop.Business.Services;

public class ShippingCalculator : IShippingCalculator
{
    // free from 100; otherwise a flat rate, lower at home
    public decimal CostFor(Address address, decimal amount)
    {
        if (amount >= 100m) return 0m;
        return address.Country == "NL" ? 4.95m : 9.95m;
    }
}
