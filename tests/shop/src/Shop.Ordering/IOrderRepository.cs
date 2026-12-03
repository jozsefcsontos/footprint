namespace Shop.Ordering;

public interface IOrderRepository
{
    void Save(Order order);
}
