namespace Shop.Ordering;

public interface IOrderService
{
    Order Place(int productId);
}
