namespace Shop.Shared;

// two types in one file: the file counts once in B and C
public interface ILogSink
{
    void Write(string message);
}

public class ConsoleLogSink : ILogSink
{
    public void Write(string message) => Console.WriteLine(message);
}
