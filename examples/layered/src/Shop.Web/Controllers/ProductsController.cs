using Microsoft.AspNetCore.Mvc;
using Shop.Business.Dtos;
using Shop.Business.Interfaces;

namespace Shop.Web.Controllers;

[Route("products")]
public class ProductsController : ShopControllerBase
{
    readonly IProductManager products;

    public ProductsController(IProductManager products)
    {
        this.products = products;
    }

    [HttpGet]
    public ActionResult List(string? search, bool includeDiscontinued = false) =>
        Run(() => Ok(products.List(search, includeDiscontinued)));

    [HttpGet("{id:int}")]
    public ActionResult Get(int id) => Run(() => Ok(products.Get(id)));

    [HttpPost]
    public ActionResult Create(CreateProductRequest request) =>
        Run(() => { var p = products.Create(request); return Created($"/products/{p.Id}", p); });

    [HttpPut("{id:int}/price")]
    public ActionResult ChangePrice(int id, ChangePriceRequest request) => Run(() => Ok(products.ChangePrice(id, request.Price)));

    [HttpPost("{id:int}/discontinue")]
    public ActionResult Discontinue(int id) => Run(() => { products.Discontinue(id); return NoContent(); });
}
