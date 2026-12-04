using Shop.Data.Entities;

namespace Shop.Business.Interfaces;

public interface IDiscountService
{
    decimal DiscountFor(Customer customer, decimal subtotal, string? couponCode);
}
