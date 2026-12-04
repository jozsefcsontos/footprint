namespace Shop.Web.Common;

public interface IEmailSender
{
    void Send(string to, string subject, string body);
}

public class ConsoleEmailSender : IEmailSender
{
    public void Send(string to, string subject, string body) =>
        Console.WriteLine($"To: {to}\nSubject: {subject}\n\n{body}\n");
}
