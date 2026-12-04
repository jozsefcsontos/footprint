using Shop.Business.Dtos;

namespace Shop.Business.Interfaces;

public interface IOrderManager
{
    PlaceOrderResult Place(PlaceOrderRequest request);
    void Cancel(int id, string reason);
    void Ship(int id, string trackingCode);
    OrderDto Get(int id);
    IReadOnlyList<OrderSummaryDto> ForCustomer(int customerId);
    int CancelAbandoned(TimeSpan olderThan);
}
