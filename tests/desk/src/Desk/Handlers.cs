namespace Desk;

public interface IRepository<T> where T : class
{
    void Add(T entity);
}

public abstract class Repository<T>(DeskDbContext db) : IRepository<T> where T : class
{
    public void Add(T entity) => db.Set<T>().Add(entity);
}

public class TicketRepository(DeskDbContext db) : Repository<Ticket>(db);

public class InvoiceRepository(DeskDbContext db) : Repository<Invoice>(db)
{
    public int Count() => db.Set<Invoice>().Count();

    private readonly DeskDbContext db = db;
}

// The controllers get RequestHandler<TicketDto> or RequestHandler<InvoiceDto>: which subclass runs depends on the type argument.
public abstract class RequestHandler<TDto>(DeskDbContext db)
{
    public void Save(TDto dto)
    {
        Validate(dto);
        Add(dto);
        Commit();
    }

    protected virtual void Validate(TDto dto) => ArgumentNullException.ThrowIfNull(dto);

    protected abstract void Add(TDto dto);

    private void Commit() => db.SaveChanges();
}

public class TicketHandler(DeskDbContext db, IRepository<Ticket> tickets) : RequestHandler<TicketDto>(db)
{
    protected override void Validate(TicketDto dto)
    {
        base.Validate(dto);
        ArgumentException.ThrowIfNullOrEmpty(dto.Title);
    }

    protected override void Add(TicketDto dto) => tickets.Add(new Ticket { Title = dto.Title });
}

public class InvoiceHandler(DeskDbContext db, IRepository<Invoice> invoices) : RequestHandler<InvoiceDto>(db)
{
    protected override void Add(InvoiceDto dto) => invoices.Add(new Invoice { Total = dto.Total });
}
