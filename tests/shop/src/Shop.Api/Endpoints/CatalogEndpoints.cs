using Shop.Catalog;

namespace Shop.Api.Endpoints;

// the lambda's IProductService parameter counts as a dependency of the class
public class CatalogEndpoints
{
    public void Map(WebApplication app)
    {
        app.MapGet("/products/{id}", (int id, IProductService products) => products.Find(id));
    }
}
