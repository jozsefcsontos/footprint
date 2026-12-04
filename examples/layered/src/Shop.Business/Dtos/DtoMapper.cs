using Shop.Data.Entities;

namespace Shop.Business.Dtos;

// one mapper for every entity, shared by all the managers
public static class DtoMapper
{
    public static ProductDto ToDto(Product p) => new(p.Id, p.Name, p.Price, p.Stock, p.Discontinued);

    public static ProductDetailsDto ToDetails(Product p) =>
        new(p.Id, p.Name, p.Description, p.Price, p.Stock, p.Discontinued, p.CreatedAt);

    public static AddressDto ToDto(Address a) => new(a.Street, a.City, a.PostalCode, a.Country);

    public static Address ToEntity(AddressDto a) => new(a.Street.Trim(), a.City.Trim(), a.PostalCode.Trim(), a.Country.Trim().ToUpperInvariant());

    public static OrderLineDto ToDto(OrderLine l) => new(l.ProductId, l.ProductName, l.Quantity, l.UnitPrice, l.UnitPrice * l.Quantity);

    public static OrderDto ToDto(Order o) =>
        new(o.Id, o.CustomerId, o.Status.ToString(), o.Lines.Select(ToDto).ToList(), ToDto(o.ShippingAddress),
            o.Subtotal, o.Discount, o.ShippingCost, o.Total, o.PlacedAt, o.ShippedAt, o.TrackingCode);

    public static OrderSummaryDto ToSummary(Order o) => new(o.Id, o.PlacedAt, o.Status.ToString(), o.Total);

    public static CustomerDto ToDto(Customer c, IReadOnlyList<Order> orders) =>
        new(c.Id, c.Name, c.Email, ToDto(c.Address), c.RegisteredAt, orders.Count,
            orders.Where(o => o.Status == OrderStatus.Shipped).Sum(o => o.Total));
}
