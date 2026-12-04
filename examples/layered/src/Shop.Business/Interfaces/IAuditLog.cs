namespace Shop.Business.Interfaces;

public interface IAuditLog
{
    void Record(string entity, int id, string action, string details = "");
    IReadOnlyList<string> Entries { get; }
}
