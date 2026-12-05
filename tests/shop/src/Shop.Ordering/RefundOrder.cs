namespace Shop.Ordering;

public record RefundOrderCommand(int OrderId);

// Reached only through the message bus: RefundsController sends a RefundOrderCommand.
public class RefundOrderHandler(IOrderRepository repository)
{
    public Task<bool> Handle(RefundOrderCommand command, CancellationToken cancellationToken)
    {
        repository.Save(new Order { Id = command.OrderId, Status = OrderStatus.Placed });
        return Task.FromResult(true);
    }
}
