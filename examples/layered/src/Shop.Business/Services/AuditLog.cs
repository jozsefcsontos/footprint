using Shop.Business.Interfaces;

namespace Shop.Business.Services;

public class AuditLog : IAuditLog
{
    readonly IClock clock;
    readonly List<string> entries = new();

    public AuditLog(IClock clock)
    {
        this.clock = clock;
    }

    public IReadOnlyList<string> Entries => entries;

    public void Record(string entity, int id, string action, string details = "")
    {
        lock (entries)
        {
            entries.Add($"{clock.Now:u} {entity} {id} {action}{(details.Length > 0 ? ": " + details : "")}");
        }
    }
}
