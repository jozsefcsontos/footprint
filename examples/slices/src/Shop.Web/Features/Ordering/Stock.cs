using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Ordering;

// stock moves when an order is placed or cancelled; shared by the ordering slices only
public class Stock
{
    readonly ShopStore store;
    readonly AuditLog audit;

    public Stock(ShopStore store, AuditLog audit)
    {
        this.store = store;
        this.audit = audit;
    }

    public void Reserve(IEnumerable<OrderLine> lines) => Move(lines, -1, "reserved");

    public void Release(IEnumerable<OrderLine> lines) => Move(lines, 1, "released");

    void Move(IEnumerable<OrderLine> lines, int sign, string action)
    {
        foreach (var line in lines)
        {
            if (!store.Products.TryGetValue(line.ProductId, out var product)) continue;
            product.Stock += sign * line.Quantity;
            audit.Record("Product", product.Id, $"stock {action}", $"{line.Quantity}, now {product.Stock}");
        }
    }
}
