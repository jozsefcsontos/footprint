using Shop.Business.Dtos;
using Shop.Business.Interfaces;
using Shop.Data.Entities;
using Shop.Data.Repositories;

namespace Shop.Business.Managers;

public class ProductManager : IProductManager
{
    readonly IProductRepository products;
    readonly IOrderRepository orders;
    readonly ICustomerRepository customers;
    readonly IPricingService pricing;
    readonly INotificationService notifications;
    readonly IAuditLog audit;
    readonly IClock clock;

    public ProductManager(IProductRepository products, IOrderRepository orders, ICustomerRepository customers,
        IPricingService pricing, INotificationService notifications, IAuditLog audit, IClock clock)
    {
        this.products = products;
        this.orders = orders;
        this.customers = customers;
        this.pricing = pricing;
        this.notifications = notifications;
        this.audit = audit;
        this.clock = clock;
    }

    public IReadOnlyList<ProductDto> List(string? search, bool includeDiscontinued) =>
        products.Search(search, includeDiscontinued).Select(DtoMapper.ToDto).ToList();

    public ProductDetailsDto Get(int id) => DtoMapper.ToDetails(Load(id));

    public ProductDetailsDto Create(CreateProductRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        if (name.Length == 0 || name.Length > 100) throw BusinessException.Invalid("A product needs a name of at most 100 characters.");
        if (request.Price <= 0) throw BusinessException.Invalid("The price must be more than zero.");
        if (request.Stock < 0) throw BusinessException.Invalid("The stock cannot be negative.");
        if (products.FindByName(name) != null) throw BusinessException.Conflict($"A product named {name} exists already.");

        var product = new Product
        {
            Name = name,
            Description = request.Description?.Trim() ?? "",
            Price = pricing.Round(request.Price),
            Stock = request.Stock,
            CreatedAt = clock.Now
        };
        products.Add(product);
        audit.Record("Product", product.Id, "created", $"{product.Name} at {product.Price}");
        return DtoMapper.ToDetails(product);
    }

    public ProductDetailsDto ChangePrice(int id, decimal price)
    {
        var product = Load(id);
        if (product.Discontinued) throw BusinessException.Conflict($"{product.Name} is discontinued.");
        if (price <= 0) throw BusinessException.Invalid("The price must be more than zero.");

        var oldPrice = product.Price;
        product.Price = pricing.Round(price);
        products.Update(product);
        audit.Record("Product", product.Id, "price changed", $"{oldPrice} to {product.Price}");

        if (pricing.IsBigDrop(oldPrice, product.Price))
        {
            var buyers = orders.CustomersOrdersWithProduct(product.Id).Select(o => o.CustomerId).Distinct();
            foreach (var customerId in buyers)
            {
                var customer = customers.Find(customerId);
                if (customer != null) notifications.PriceDropped(customer, product, oldPrice);
            }
        }
        return DtoMapper.ToDetails(product);
    }

    public void Discontinue(int id)
    {
        var product = Load(id);
        if (product.Discontinued) return;
        var open = orders.OpenOrdersWithProduct(product.Id);
        if (open.Count > 0) throw BusinessException.Conflict($"{product.Name} is in {open.Count} open order(s).");

        product.Discontinued = true;
        products.Update(product);
        audit.Record("Product", product.Id, "discontinued");
    }

    Product Load(int id) => products.Find(id) ?? throw BusinessException.NotFound("Product", id);
}
