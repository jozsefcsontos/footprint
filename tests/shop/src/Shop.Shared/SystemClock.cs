namespace Shop.Shared;

public class SystemClock : IClock
{
    public DateTime Now() => DateTime.UtcNow;
}
