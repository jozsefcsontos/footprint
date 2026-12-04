using Microsoft.AspNetCore.Mvc;
using Shop.Business;

namespace Shop.Web.Controllers;

[ApiController]
public abstract class ShopControllerBase : ControllerBase
{
    // turns the business layer's exceptions into HTTP answers
    protected ActionResult Run(Func<ActionResult> action)
    {
        try
        {
            return action();
        }
        catch (BusinessException e)
        {
            return e.Kind switch
            {
                ErrorKind.NotFound => NotFound(e.Message),
                ErrorKind.Conflict => Conflict(e.Message),
                _ => BadRequest(e.Message)
            };
        }
    }
}
