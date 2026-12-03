using Microsoft.AspNetCore.Mvc;
using Shop.Ordering;

namespace Shop.Api.Controllers;

[ApiController]
[Route("orders")]
public class OrdersController(IOrderService orders) : ControllerBase
{
    [HttpPost]
    public Order Post(int productId) => orders.Place(productId);

    [HttpGet("ping")]
    public string Ping() => "pong";

    // Archive calls Sweep first, which enters the Walk <-> Sweep cycle from the other side than Prepare does.
    // The longest chain is Archive -> Prepare -> Walk -> Sweep: depth 4, whichever call is visited first.
    [HttpDelete("{id}")]
    public void Archive(int id)
    {
        Sweep(id);
        Prepare(id);
    }

    private void Prepare(int id) => Walk(id);

    private void Walk(int id) => Sweep(id - 1);

    private void Sweep(int id)
    {
        if (id > 0) Walk(id);
    }

    // a static helper next to instance methods is not an entry point
    public static string Version() => "1";
}
