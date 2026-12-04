namespace Shop.Web.Domain;

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public Address Address { get; set; } = new("", "", "", "");
    public DateTime RegisteredAt { get; set; }
}

public record Address(string Street, string City, string PostalCode, string Country)
{
    public override string ToString() => $"{Street}, {PostalCode} {City}, {Country}";
}
