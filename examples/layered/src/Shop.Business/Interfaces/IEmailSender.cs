namespace Shop.Business.Interfaces;

public interface IEmailSender
{
    void Send(string to, string subject, string body);
}
