using Shop.Web.Data;

namespace Shop.Web.Features.Catalog;

public static class GetProductEndpoint
{
    public static void MapGetProduct(this IEndpointRouteBuilder app) =>
        app.MapGet("/products/{id:int}", (int id, GetProductHandler handler) => handler.Handle(id));
}

public record ProductDetails(int Id, string Name, string Description, decimal Price, int Stock, bool Discontinued, DateTime CreatedAt);

public class GetProductHandler
{
    readonly ShopStore store;

    public GetProductHandler(ShopStore store)
    {
        this.store = store;
    }

    public IResult Handle(int id) =>
        store.Products.TryGetValue(id, out var p)
            ? Results.Ok(new ProductDetails(p.Id, p.Name, p.Description, p.Price, p.Stock, p.Discontinued, p.CreatedAt))
            : Results.NotFound($"Product {id} was not found.");
}
