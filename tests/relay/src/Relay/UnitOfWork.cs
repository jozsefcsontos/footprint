using Microsoft.AspNetCore.Mvc.RazorPages;
using Vendor;

namespace Relay;

// The handler changes the account but does not save: the decorator around every ICommandHandler<T> does.
// The bus reaches the handler directly, so SaveChanges is in no call tree of the controller.
public interface ICommandHandler<T>
{
    Task Handle(T command);
}

public record RenameAccount(int Id, string Name);

public class RenameAccountHandler(RelayDbContext db) : ICommandHandler<RenameAccount>
{
    public async Task Handle(RenameAccount command)
    {
        var account = await db.Accounts.FindAsync(command.Id);
        account!.Name = command.Name;
    }
}

public class UnitOfWorkDecorator<T>(ICommandHandler<T> inner, RelayDbContext db) : ICommandHandler<T>
{
    public async Task Handle(T command)
    {
        await inner.Handle(command);
        await db.SaveChangesAsync();
    }
}

public class RenameController(IBus bus)
{
    public Task Rename() => bus.Send(new RenameAccount(1, "renamed"));
}

// A Razor Page: its OnGet/OnPost handlers are entry points.
public class AccountPage(RelayDbContext db) : PageModel
{
    public void OnGet() { }

    public async Task OnPostAsync()
    {
        db.Accounts.Add(new Account());
        await db.SaveChangesAsync();
    }
}
