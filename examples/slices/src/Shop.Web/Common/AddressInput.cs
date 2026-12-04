using Shop.Web.Domain;

namespace Shop.Web.Common;

// the address as a request sends it, used by registering and by changing an address
public record AddressInput(string Street, string City, string PostalCode, string Country)
{
    public bool IsValid => !string.IsNullOrWhiteSpace(Street) && !string.IsNullOrWhiteSpace(City)
        && !string.IsNullOrWhiteSpace(PostalCode) && Country?.Trim().Length == 2;

    public const string Problem = "An address needs a street, city, postal code and a two-letter country code.";

    public Address ToAddress() => new(Street.Trim(), City.Trim(), PostalCode.Trim(), Country.Trim().ToUpperInvariant());
}
