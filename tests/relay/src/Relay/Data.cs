using Microsoft.EntityFrameworkCore;

namespace Relay;

public class Account { public int Id { get; set; } public string Name { get; set; } = ""; }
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
