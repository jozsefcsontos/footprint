using Shop.Data.Entities;

namespace Shop.Business.Interfaces;

public interface IInventoryService
{
    void EnsureAvailable(Product product, int quantity);
    void Reserve(IEnumerable<OrderLine> lines);
    void Release(IEnumerable<OrderLine> lines);
}
