using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public class CustomerRepository : ICustomerRepository
{
    readonly ShopStore store;

    public CustomerRepository(ShopStore store)
    {
        this.store = store;
    }

    public Customer? Find(int id) => store.Customers.GetValueOrDefault(id);

    public IReadOnlyList<Customer> All() => store.Customers.Values.OrderBy(c => c.Id).ToList();

    public void Add(Customer item)
    {
        item.Id = store.NextId();
        store.Customers[item.Id] = item;
    }

    public void Update(Customer item) => store.Customers[item.Id] = item;

    public void Remove(int id) => store.Customers.Remove(id);

    public Customer? FindByEmail(string email) =>
        store.Customers.Values.FirstOrDefault(c => string.Equals(c.Email, email, StringComparison.OrdinalIgnoreCase));
}
