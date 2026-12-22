namespace Relay;

public class TagsController(RelayDbContext db)
{
    public void Tag(int id)
    {
        var account = db.Accounts.Find(id)!;
        account.Tag("new");
        new TagCloud().Add("new");
        db.SaveChanges();
    }
}
