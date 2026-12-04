using Microsoft.AspNetCore.Mvc;
using Shop.Business.Dtos;
using Shop.Business.Interfaces;

namespace Shop.Web.Controllers;

[Route("orders")]
public class OrdersController : ShopControllerBase
{
    readonly IOrderManager orders;

    public OrdersController(IOrderManager orders)
    {
        this.orders = orders;
    }

    [HttpPost]
    public ActionResult Place(PlaceOrderRequest request) =>
        Run(() => { var r = orders.Place(request); return Created($"/orders/{r.OrderId}", r); });

    [HttpPost("{id:int}/cancel")]
    public ActionResult Cancel(int id, CancelOrderRequest request) => Run(() => { orders.Cancel(id, request.Reason); return NoContent(); });

    [HttpPost("{id:int}/ship")]
    public ActionResult Ship(int id, ShipOrderRequest request) => Run(() => { orders.Ship(id, request.TrackingCode); return NoContent(); });

    [HttpGet("{id:int}")]
    public ActionResult Get(int id) => Run(() => Ok(orders.Get(id)));

    [HttpGet("/customers/{customerId:int}/orders")]
    public ActionResult ForCustomer(int customerId) => Run(() => Ok(orders.ForCustomer(customerId)));
}
