namespace Shop.Shared;

// Stands in for a message bus library (SlimMessageBus, MediatR, Wolverine): an interface with no implementation in the
// codebase. Footprint follows bus.Send(message) to the handler of the message's type.
public interface IMessageBus
{
    Task<TResponse> Send<TResponse>(object request, CancellationToken cancellationToken = default);
}
