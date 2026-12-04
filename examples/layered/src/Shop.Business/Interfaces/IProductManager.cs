using Shop.Business.Dtos;

namespace Shop.Business.Interfaces;

public interface IProductManager
{
    IReadOnlyList<ProductDto> List(string? search, bool includeDiscontinued);
    ProductDetailsDto Get(int id);
    ProductDetailsDto Create(CreateProductRequest request);
    ProductDetailsDto ChangePrice(int id, decimal price);
    void Discontinue(int id);
}
