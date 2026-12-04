namespace Shop.Business.Dtos;

public record AddressDto(string Street, string City, string PostalCode, string Country);
public record RegisterCustomerRequest(string Name, string Email, AddressDto Address);
public record ChangeAddressRequest(AddressDto Address);
public record CustomerDto(int Id, string Name, string Email, AddressDto Address, DateTime RegisteredAt, int Orders, decimal TotalSpent);
