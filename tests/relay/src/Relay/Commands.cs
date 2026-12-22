using Vendor;

namespace Relay;

// The controller knows the command; the module and the executor only pass on an ICommand to the bus.
public interface ICommand;
public record OpenAccount(string Name) : ICommand;
public record CloseAccount(int Id) : ICommand;

public interface IAccountsModule
{
    Task Execute(ICommand command);
}

public class AccountsModule(IBus bus) : IAccountsModule
{
    public Task Execute(ICommand command) => Executor.Run(bus, command);
}

static class Executor
{
    public static Task Run(IBus bus, ICommand command) => bus.Send(command);
}

public class OpenAccountHandler(RelayDbContext db)
{
    public async Task Handle(OpenAccount command)
    {
        db.Accounts.Add(new Account { Name = command.Name });
        await db.SaveChangesAsync();
    }
}

public class CloseAccountHandler(RelayDbContext db)
{
    public async Task Handle(CloseAccount command)
    {
        var account = await db.Accounts.FindAsync(command.Id);
        db.Accounts.Remove(account!);
        await db.SaveChangesAsync();
    }
}

public class AccountsController(IAccountsModule module)
{
    public Task Open() => module.Execute(new OpenAccount("new"));
    public Task Close() => module.Execute(new CloseAccount(1));
}
