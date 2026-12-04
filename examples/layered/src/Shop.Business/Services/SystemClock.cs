using Shop.Business.Interfaces;

namespace Shop.Business.Services;

public class SystemClock : IClock
{
    public DateTime Now => DateTime.UtcNow;
}
