using Microsoft.EntityFrameworkCore;

namespace Relay;

public class Account
{
    private readonly List<string> _tags = [];
    public int Id { get; set; }
    public string Name { get; set; } = "";

    // the entity changes its own collection
    public void Tag(string tag) => _tags.Add(tag);
}

// not an entity: changing its own collection is no write
public class TagCloud
{
    private readonly List<string> _words = [];
    public void Add(string word) => _words.Add(word);
}
public class Note { public int Id { get; set; } public string Text { get; set; } = ""; }
public class Audit { public int Id { get; set; } }

public class AccountModel { public string Name { get; set; } = ""; }
public class NoteModel { public string Text { get; set; } = ""; }

public class RelayDbContext(DbContextOptions<RelayDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<Audit> Audits => Set<Audit>();
}
