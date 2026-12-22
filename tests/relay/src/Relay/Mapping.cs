namespace Relay;

// MapTo<TFrom, TTo> only knows IMapper<TFrom, TTo>; the call site knows it is an IMapper<Account, AccountModel>.
public interface IMapper<TFrom, TTo>
{
    void Map(TFrom from, TTo to);
}

public static class MapperExtensions
{
    public static TTo MapTo<TFrom, TTo>(this IMapper<TFrom, TTo> mapper, TFrom from) where TTo : new()
    {
        var to = new TTo();
        mapper.Map(from, to);
        return to;
    }
}

public class AccountMapper : IMapper<Account, AccountModel>
{
    public void Map(Account from, AccountModel to) => to.Name = from.Name;
}

public class NoteMapper(RelayDbContext db) : IMapper<Note, NoteModel>
{
    public void Map(Note from, NoteModel to)
    {
        to.Text = from.Text;
        db.Audits.Add(new Audit());
        db.SaveChanges();
    }
}

public class ReportsController(IMapper<Account, AccountModel> mapper, RelayDbContext db)
{
    public AccountModel Show(int id) => mapper.MapTo(db.Accounts.Find(id)!);
}
