namespace Shop.Business;

public enum ErrorKind { Invalid, NotFound, Conflict }

public class BusinessException : Exception
{
    public BusinessException(ErrorKind kind, string message) : base(message)
    {
        Kind = kind;
    }

    public ErrorKind Kind { get; }

    public static BusinessException NotFound(string what, int id) => new(ErrorKind.NotFound, $"{what} {id} was not found.");
    public static BusinessException Invalid(string message) => new(ErrorKind.Invalid, message);
    public static BusinessException Conflict(string message) => new(ErrorKind.Conflict, message);
}
