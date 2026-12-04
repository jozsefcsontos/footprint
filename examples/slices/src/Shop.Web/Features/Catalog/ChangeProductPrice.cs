using Shop.Web.Common;
using Shop.Web.Data;

namespace Shop.Web.Features.Catalog;

public static class ChangeProductPriceEndpoint
{
    public static void MapChangeProductPrice(this IEndpointRouteBuilder app) =>
        app.MapPut("/products/{id:int}/price", (int id, ChangeProductPriceRequest request, ChangeProductPriceHandler handler) =>
            handler.Handle(id, request));
}

public record ChangeProductPriceRequest(decimal Price);

public class ChangeProductPriceHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;
    readonly IEmailSender email;

    public ChangeProductPriceHandler(ShopStore store, AuditLog audit, IEmailSender email)
    {
        this.store = store;
        this.audit = audit;
        this.email = email;
    }

    public IResult Handle(int id, ChangeProductPriceRequest request)
    {
        if (!store.Products.TryGetValue(id, out var product)) return Results.NotFound($"Product {id} was not found.");
        if (product.Discontinued) return Results.Conflict($"{product.Name} is discontinued.");
        if (request.Price <= 0) return Results.BadRequest("The price must be more than zero.");

        var oldPrice = product.Price;
        product.Price = Money.Round(request.Price);
        audit.Record("Product", product.Id, "price changed", $"{oldPrice} to {product.Price}");

        // a drop of more than 20% is worth telling earlier buyers about
        if (product.Price < oldPrice * 0.8m)
        {
            var buyers = store.Orders.Values.Where(o => o.Lines.Any(l => l.ProductId == id)).Select(o => o.CustomerId).Distinct();
            foreach (var customerId in buyers)
            {
                if (!store.Customers.TryGetValue(customerId, out var customer)) continue;
                email.Send(customer.Email, $"{product.Name} is now cheaper",
                    $"Hello {customer.Name},\n\n{product.Name}, which you ordered before, now costs {product.Price:0.00} instead of {oldPrice:0.00}.");
            }
        }
        return Results.Ok(new ProductDetails(product.Id, product.Name, product.Description, product.Price, product.Stock, false, product.CreatedAt));
    }
}
