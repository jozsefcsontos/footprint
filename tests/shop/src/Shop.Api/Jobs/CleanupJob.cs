using Shop.Ordering;
using Shop.Shared;

namespace Shop.Api.Jobs;

// the repository is injected but never called: it counts in C, not in B
public class CleanupJob(IOrderRepository orders, ILogSink log)
{
    public void Execute() => Run();

    private void Run() => log.Write("Cleaning up");
}
