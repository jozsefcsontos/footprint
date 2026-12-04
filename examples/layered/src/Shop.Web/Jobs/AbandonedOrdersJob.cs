using Shop.Business.Interfaces;

namespace Shop.Web.Jobs;

// once a day: cancels orders that were not shipped within two weeks
public class AbandonedOrdersJob : BackgroundService
{
    static readonly TimeSpan MaxAge = TimeSpan.FromDays(14);
    readonly IOrderManager orders;

    public AbandonedOrdersJob(IOrderManager orders)
    {
        this.orders = orders;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var cancelled = orders.CancelAbandoned(MaxAge);
            if (cancelled > 0) Console.WriteLine($"Cancelled {cancelled} abandoned order(s).");
            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
        }
    }
}
