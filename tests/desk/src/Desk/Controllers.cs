using System.Data;
using Dapper;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Desk;

[ApiController]
[Route("tickets")]
public class TicketsController(RequestHandler<TicketDto> handler, DeskDbContext db) : ControllerBase
{
    [HttpPost]
    public void Create(TicketDto dto) => handler.Save(dto);

    [HttpGet("{id}")]
    public Ticket Get(int id) => db.Tickets.AsTracking().Include(t => t.Customer).First(t => t.Id == id);

    [HttpPost("{id}/close")]
    public void Close(int id)
    {
        var ticket = db.Tickets.First(t => t.Id == id);
        ticket.Close();
        db.SaveChanges();
    }

    // changes the object it returns, but never saves it
    [HttpGet("{id}/preview")]
    public Ticket Preview(int id)
    {
        var ticket = db.Tickets.First(t => t.Id == id);
        ticket.Title = "Preview: " + ticket.Title;
        return ticket;
    }

    [HttpPost("{id}/notes")]
    public void AddNote(int id, string text)
    {
        var ticket = db.Tickets.First(t => t.Id == id);
        ticket.Notes.Add(new Note { Text = text });
        db.SaveChanges();
    }

    [HttpPost("{id}/customer")]
    public void Assign(int id, string name)
    {
        var ticket = db.Tickets.First(t => t.Id == id);
        var customer = db.Customers.FirstOrDefault(c => c.Name == name);
        ticket.Customer = customer ?? new Customer { Name = name };
        db.SaveChanges();
    }

    [HttpPut]
    public void Replace(Ticket ticket)
    {
        db.Entry(ticket).State = EntityState.Modified;
        db.SaveChanges();
    }

    [HttpDelete("{id}")]
    public void Delete(int id) => db.Tickets.Where(t => t.Id == id).ExecuteDelete();
}

[ApiController]
[Route("invoices")]
public class InvoicesController(RequestHandler<InvoiceDto> handler, DeskDbContext db, IDbConnection connection) : ControllerBase
{
    [HttpPost]
    public void Create(InvoiceDto dto) => handler.Save(dto);

    [HttpPost("recount")]
    public int Recount() => connection.Execute("UPDATE Invoices SET Total = 0");

    [HttpDelete]
    public void Purge() => Wipe<Invoice>();

    public void PurgeAny<T>() where T : class => Wipe<T>();

    private void Wipe<T>() where T : class
    {
        db.Set<T>().RemoveRange(db.Set<T>());
        db.SaveChanges();
    }
}
