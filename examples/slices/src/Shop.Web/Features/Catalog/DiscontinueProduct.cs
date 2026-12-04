using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Catalog;

public static class DiscontinueProductEndpoint
{
    public static void MapDiscontinueProduct(this IEndpointRouteBuilder app) =>
        app.MapPost("/products/{id:int}/discontinue", (int id, DiscontinueProductHandler handler) => handler.Handle(id));
}

public class DiscontinueProductHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;

    public DiscontinueProductHandler(ShopStore store, AuditLog audit)
    {
        this.store = store;
        this.audit = audit;
    }

    public IResult Handle(int id)
    {
        if (!store.Products.TryGetValue(id, out var product)) return Results.NotFound($"Product {id} was not found.");
        if (product.Discontinued) return Results.NoContent();
        var open = store.Orders.Values.Count(o => o.Status == OrderStatus.Placed && o.Lines.Any(l => l.ProductId == id));
        if (open > 0) return Results.Conflict($"{product.Name} is in {open} open order(s).");

        product.Discontinued = true;
        audit.Record("Product", product.Id, "discontinued");
        return Results.NoContent();
    }
}
