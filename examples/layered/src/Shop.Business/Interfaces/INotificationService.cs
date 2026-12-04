using Shop.Data.Entities;

namespace Shop.Business.Interfaces;

public interface INotificationService
{
    void CustomerWelcome(Customer customer);
    void AddressChanged(Customer customer);
    void OrderPlaced(Customer customer, Order order);
    void OrderShipped(Customer customer, Order order);
    void OrderCancelled(Customer customer, Order order);
    void PriceDropped(Customer customer, Product product, decimal oldPrice);
}
