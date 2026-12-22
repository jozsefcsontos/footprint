namespace Relay;

// Run calls Export on every exporter: more classes than "wideDispatch" allows, so what they write is uncertain.
public interface IExporter
{
    void Export();
}

public class CsvExporter(RelayDbContext db) : IExporter
{
    public void Export() { db.Audits.Add(new Audit()); db.SaveChanges(); }
}

public class XmlExporter(RelayDbContext db) : IExporter
{
    public void Export() { db.Notes.Add(new Note()); db.SaveChanges(); }
}

public class JsonExporter(RelayDbContext db) : IExporter
{
    public void Export() { db.Accounts.Add(new Account()); db.SaveChanges(); }
}

public class ExportController(IEnumerable<IExporter> exporters, RelayDbContext db)
{
    public void Run()
    {
        foreach (var exporter in exporters) exporter.Export();
        db.Audits.Add(new Audit());
        db.SaveChanges();
    }
}
