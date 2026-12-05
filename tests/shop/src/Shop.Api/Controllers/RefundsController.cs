using Microsoft.AspNetCore.Mvc;
using Shop.Ordering;
using Shop.Shared;

namespace Shop.Api.Controllers;

[ApiController]
[Route("refunds")]
public class RefundsController(IMessageBus bus) : ControllerBase
{
    [HttpPost("{id}")]
    public Task<bool> Post(int id) => bus.Send<bool>(new RefundOrderCommand(id));
}
