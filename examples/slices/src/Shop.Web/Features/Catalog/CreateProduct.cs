using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Catalog;

public static class CreateProductEndpoint
{
    public static void MapCreateProduct(this IEndpointRouteBuilder app) =>
        app.MapPost("/products", (CreateProductRequest request, CreateProductHandler handler) => handler.Handle(request));
}

public record CreateProductRequest(string Name, string Description, decimal Price, int Stock);

public class CreateProductHandler
{
    readonly ShopStore store;
    readonly AuditLog audit;
    readonly IClock clock;

    public CreateProductHandler(ShopStore store, AuditLog audit, IClock clock)
    {
        this.store = store;
        this.audit = audit;
        this.clock = clock;
    }

    public IResult Handle(CreateProductRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > 100) return Results.BadRequest("A product needs a name of at most 100 characters.");
        if (request.Price <= 0) return Results.BadRequest("The price must be more than zero.");
        if (request.Stock < 0) return Results.BadRequest("The stock cannot be negative.");
        if (store.Products.Values.Any(p => string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase)))
            return Results.Conflict($"A product named {name} exists already.");

        var product = new Product
        {
            Id = store.NextId(),
            Name = name,
            Description = request.Description?.Trim() ?? "",
            Price = Money.Round(request.Price),
            Stock = request.Stock,
            CreatedAt = clock.Now
        };
        store.Products[product.Id] = product;
        audit.Record("Product", product.Id, "created", $"{product.Name} at {product.Price}");
        return Results.Created($"/products/{product.Id}",
            new ProductDetails(product.Id, product.Name, product.Description, product.Price, product.Stock, false, product.CreatedAt));
    }
}
