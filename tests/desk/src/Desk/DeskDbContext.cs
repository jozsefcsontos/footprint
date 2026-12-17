using Microsoft.EntityFrameworkCore;

namespace Desk;

// Invoice has no DbSet here: it is found through Set<Invoice>()
public class DeskDbContext(DbContextOptions<DeskDbContext> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<Archive> Archives => Set<Archive>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Note>().HasKey(n => n.Id);
    }
}
