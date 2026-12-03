using Shop.Catalog;

namespace Shop.Api.Endpoints;

// the usual Minimal API style: a static class with a static extension method; its static method is an entry point
public static class ProductEndpoints
{
    public static void MapProducts(this WebApplication app)
    {
        app.MapGet("/products/{id}/name", (int id, IProductService products) => products.Find(id).Name);
    }
}
