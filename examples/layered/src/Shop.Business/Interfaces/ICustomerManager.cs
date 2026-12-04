using Shop.Business.Dtos;

namespace Shop.Business.Interfaces;

public interface ICustomerManager
{
    CustomerDto Register(RegisterCustomerRequest request);
    CustomerDto Get(int id);
    CustomerDto ChangeAddress(int id, AddressDto address);
}
