using Microsoft.AspNetCore.Mvc;
using Shop.Business.Dtos;
using Shop.Business.Interfaces;

namespace Shop.Web.Controllers;

[Route("customers")]
public class CustomersController : ShopControllerBase
{
    readonly ICustomerManager customers;

    public CustomersController(ICustomerManager customers)
    {
        this.customers = customers;
    }

    [HttpPost]
    public ActionResult Register(RegisterCustomerRequest request) =>
        Run(() => { var c = customers.Register(request); return Created($"/customers/{c.Id}", c); });

    [HttpGet("{id:int}")]
    public ActionResult Get(int id) => Run(() => Ok(customers.Get(id)));

    [HttpPut("{id:int}/address")]
    public ActionResult ChangeAddress(int id, ChangeAddressRequest request) => Run(() => Ok(customers.ChangeAddress(id, request.Address)));
}
