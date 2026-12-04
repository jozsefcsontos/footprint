namespace Shop.Business.Dtos;

public record ProductDto(int Id, string Name, decimal Price, int Stock, bool Discontinued);
public record ProductDetailsDto(int Id, string Name, string Description, decimal Price, int Stock, bool Discontinued, DateTime CreatedAt);
public record CreateProductRequest(string Name, string Description, decimal Price, int Stock);
public record ChangePriceRequest(decimal Price);
