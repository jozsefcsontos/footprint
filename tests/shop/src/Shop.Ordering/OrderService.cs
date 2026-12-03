using Shop.Catalog;

namespace Shop.Ordering;

// IClock and ILogSink come from the <Using Include="Shop.Shared" /> in the project file
public class OrderService : IOrderService
{
    private readonly IOrderRepository _orders;
    private readonly IProductService _products;
    private readonly Lazy<IClock> _clock;
    private readonly ILogSink _log;

    public OrderService(IOrderRepository orders, IProductService products, Lazy<IClock> clock, ILogSink log)
    {
        _orders = orders;
        _products = products;
        _clock = clock;
        _log = log;
    }

    public Order Place(int productId)
    {
        var product = _products.Find(productId);
        var order = new Order { Id = product.Id, Status = OrderStatus.Placed };
        _orders.Save(order);
        Log("Placed order " + order.Id);
        return order;
    }

    private void Log(string message) => _log.Write(message);
}
