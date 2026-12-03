namespace Shop.Ordering;

// ShopDbContext comes from the global using in GlobalUsings.cs
public class OrderRepository(ShopDbContext db) : IOrderRepository
{
    public void Save(Order order)
    {
        db.Add(order);
        db.SaveChanges();
    }
}
