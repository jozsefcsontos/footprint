using Shop.Data.Entities;

namespace Shop.Data.Repositories;

public interface ICustomerRepository : IRepository<Customer>
{
    Customer? FindByEmail(string email);
}
