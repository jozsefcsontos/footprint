using Shop.Web.Data;

namespace Shop.Web.Features.Catalog;

public static class ListProductsEndpoint
{
    public static void MapListProducts(this IEndpointRouteBuilder app) =>
        app.MapGet("/products", (string? search, bool? includeDiscontinued, ListProductsHandler handler) =>
            handler.Handle(search, includeDiscontinued ?? false));
}

public record ListProductsItem(int Id, string Name, decimal Price, int Stock, bool Discontinued);

public class ListProductsHandler
{
    readonly ShopStore store;

    public ListProductsHandler(ShopStore store)
    {
        this.store = store;
    }

    public IResult Handle(string? search, bool includeDiscontinued) =>
        Results.Ok(store.Products.Values
            .Where(p => includeDiscontinued || !p.Discontinued)
            .Where(p => string.IsNullOrWhiteSpace(search) || p.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderBy(p => p.Name)
            .Select(p => new ListProductsItem(p.Id, p.Name, p.Price, p.Stock, p.Discontinued))
            .ToList());
}
