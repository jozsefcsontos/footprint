namespace Microsoft.EntityFrameworkCore;

public class ChangeTracker
{
    public void Clear() { }
}

public class DbContext
{
    public ChangeTracker ChangeTracker { get; } = new();
    public void Add(object entity) { }
    public int SaveChanges() => 0;
}
