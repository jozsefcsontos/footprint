using Shop.Web.Common;
using Shop.Web.Data;
using Shop.Web.Domain;

namespace Shop.Web.Features.Ordering;

// once a day: cancels orders that were not shipped within two weeks
public class AbandonedOrdersJob : BackgroundService
{
    static readonly TimeSpan MaxAge = TimeSpan.FromDays(14);
    readonly ShopStore store;
    readonly CancelOrderHandler cancel;
    readonly IClock clock;

    public AbandonedOrdersJob(ShopStore store, CancelOrderHandler cancel, IClock clock)
    {
        this.store = store;
        this.cancel = cancel;
        this.clock = clock;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var abandoned = store.Orders.Values.Where(o => o.Status == OrderStatus.Placed && o.PlacedAt < clock.Now - MaxAge).ToList();
            foreach (var order in abandoned)
                cancel.Cancel(order, $"not shipped within {MaxAge.TotalDays:0} days");
            if (abandoned.Count > 0) Console.WriteLine($"Cancelled {abandoned.Count} abandoned order(s).");
            await Task.Delay(TimeSpan.FromDays(1), stoppingToken);
        }
    }
}
