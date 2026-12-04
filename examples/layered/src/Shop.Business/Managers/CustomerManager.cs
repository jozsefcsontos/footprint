using Shop.Business.Dtos;
using Shop.Business.Interfaces;
using Shop.Data.Entities;
using Shop.Data.Repositories;

namespace Shop.Business.Managers;

public class CustomerManager : ICustomerManager
{
    readonly ICustomerRepository customers;
    readonly IOrderRepository orders;
    readonly INotificationService notifications;
    readonly IAuditLog audit;
    readonly IClock clock;

    public CustomerManager(ICustomerRepository customers, IOrderRepository orders, INotificationService notifications,
        IAuditLog audit, IClock clock)
    {
        this.customers = customers;
        this.orders = orders;
        this.notifications = notifications;
        this.audit = audit;
        this.clock = clock;
    }

    public CustomerDto Register(RegisterCustomerRequest request)
    {
        var name = request.Name?.Trim() ?? "";
        var email = request.Email?.Trim() ?? "";
        if (name.Length == 0) throw BusinessException.Invalid("A customer needs a name.");
        if (!email.Contains('@')) throw BusinessException.Invalid("The e-mail address is not valid.");
        ValidateAddress(request.Address);
        if (customers.FindByEmail(email) != null) throw BusinessException.Conflict($"{email} is registered already.");

        var customer = new Customer { Name = name, Email = email, Address = DtoMapper.ToEntity(request.Address), RegisteredAt = clock.Now };
        customers.Add(customer);
        audit.Record("Customer", customer.Id, "registered", email);
        notifications.CustomerWelcome(customer);
        return DtoMapper.ToDto(customer, Array.Empty<Order>());
    }

    public CustomerDto Get(int id)
    {
        var customer = Load(id);
        return DtoMapper.ToDto(customer, orders.ForCustomer(id));
    }

    public CustomerDto ChangeAddress(int id, AddressDto address)
    {
        var customer = Load(id);
        ValidateAddress(address);
        customer.Address = DtoMapper.ToEntity(address);
        customers.Update(customer);

        // orders that have not shipped yet go to the new address
        var open = orders.ForCustomer(id).Where(o => o.Status == OrderStatus.Placed).ToList();
        foreach (var order in open)
        {
            order.ShippingAddress = customer.Address;
            orders.Update(order);
        }
        audit.Record("Customer", customer.Id, "address changed", $"{open.Count} open order(s) updated");
        notifications.AddressChanged(customer);
        return DtoMapper.ToDto(customer, orders.ForCustomer(id));
    }

    static void ValidateAddress(AddressDto? address)
    {
        if (address == null || string.IsNullOrWhiteSpace(address.Street) || string.IsNullOrWhiteSpace(address.City)
            || string.IsNullOrWhiteSpace(address.PostalCode) || address.Country?.Trim().Length != 2)
            throw BusinessException.Invalid("An address needs a street, city, postal code and a two-letter country code.");
    }

    Customer Load(int id) => customers.Find(id) ?? throw BusinessException.NotFound("Customer", id);
}
