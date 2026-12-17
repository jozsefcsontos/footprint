namespace Desk;

public class Ticket
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public bool Closed { get; set; }
    public Customer? Customer { get; set; }
    public List<Note> Notes { get; set; } = [];

    public void Close() => Closed = true;
}

public class Note
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
}

public class Customer
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
}

public class Invoice
{
    public int Id { get; set; }
    public decimal Total { get; set; }
}

// mapped, but no entry point uses it
public class Archive
{
    public int Id { get; set; }
}

public record TicketDto(string Title);
public record InvoiceDto(decimal Total);
