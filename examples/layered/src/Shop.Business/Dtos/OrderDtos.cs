namespace Shop.Business.Dtos;

public record PlaceOrderRequest(int CustomerId, List<PlaceOrderLineRequest> Lines, string? CouponCode);
public record PlaceOrderLineRequest(int ProductId, int Quantity);
public record PlaceOrderResult(int OrderId, decimal Total);
public record CancelOrderRequest(string Reason);
public record ShipOrderRequest(string TrackingCode);
public record OrderDto(int Id, int CustomerId, string Status, List<OrderLineDto> Lines, AddressDto ShippingAddress,
    decimal Subtotal, decimal Discount, decimal ShippingCost, decimal Total, DateTime PlacedAt, DateTime? ShippedAt, string? TrackingCode);
public record OrderLineDto(int ProductId, string ProductName, int Quantity, decimal UnitPrice, decimal LineTotal);
public record OrderSummaryDto(int Id, DateTime PlacedAt, string Status, decimal Total);
