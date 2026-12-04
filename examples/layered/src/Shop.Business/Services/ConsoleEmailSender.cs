using Shop.Business.Interfaces;

namespace Shop.Business.Services;

public class ConsoleEmailSender : IEmailSender
{
    public void Send(string to, string subject, string body) =>
        Console.WriteLine($"To: {to}\nSubject: {subject}\n\n{body}\n");
}
