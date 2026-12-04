using Shop.Business.Interfaces;
using Shop.Data.Entities;
using Shop.Data.Repositories;

namespace Shop.Business.Services;

public class InventoryService : IInventoryService
{
    readonly IProductRepository products;
    readonly IAuditLog audit;

    public InventoryService(IProductRepository products, IAuditLog audit)
    {
        this.products = products;
        this.audit = audit;
    }

    public void EnsureAvailable(Product product, int quantity)
    {
        if (product.Discontinued) throw BusinessException.Conflict($"{product.Name} is discontinued.");
        if (product.Stock < quantity) throw BusinessException.Conflict($"Only {product.Stock} of {product.Name} in stock.");
    }

    public void Reserve(IEnumerable<OrderLine> lines) => Move(lines, -1, "reserved");

    public void Release(IEnumerable<OrderLine> lines) => Move(lines, 1, "released");

    void Move(IEnumerable<OrderLine> lines, int sign, string action)
    {
        foreach (var line in lines)
        {
            var product = products.Find(line.ProductId) ?? throw BusinessException.NotFound("Product", line.ProductId);
            product.Stock += sign * line.Quantity;
            products.Update(product);
            audit.Record("Product", product.Id, $"stock {action}", $"{line.Quantity}, now {product.Stock}");
        }
    }
}
