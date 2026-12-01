namespace FunctionInjection.Benchmarks;

// The operation of every benchmark: get an order by its id, from a scoped repository, as with a DbContext.

public sealed record Order(int Id, decimal Total);

/// <summary>The repository: scoped, so that whatever uses it is created in the scope of the request.</summary>
public sealed class OrderRepository
{
    private static readonly Task<Order> Found = Task.FromResult(new Order(42, 99.90m));

    // Completed and cached: the benchmarks measure the way the call gets here, not the work it does.
    public Task<Order> FindAsync(int id) => Found;

    public ValueTask<Order> FindValueAsync(int id) => new(Found.Result);
}

/// <summary>What the behaviours around the calls count: proof that they ran.</summary>
public sealed class CallCounter
{
    public long Calls { get; set; }
}

// 1. A service with an interface, the way most applications are written.

public interface IOrderService
{
    Task<Order> GetAsync(int id, CancellationToken cancellationToken);
}

public sealed class OrderService(OrderRepository orders) : IOrderService
{
    public Task<Order> GetAsync(int id, CancellationToken cancellationToken) => orders.FindAsync(id);
}

/// <summary>A decorator written by hand, the classic way to put behaviour around a service.</summary>
public sealed class CountingOrderService(IOrderService inner, CallCounter counter) : IOrderService
{
    public Task<Order> GetAsync(int id, CancellationToken cancellationToken)
    {
        counter.Calls++;
        return inner.GetAsync(id, cancellationToken);
    }
}

// 2. A function.

public delegate Task<Order> GetOrder(int id, CancellationToken cancellationToken);

public static class OrderFunctions
{
    [Function]
    public static GetOrder GetOrder(OrderRepository orders) => (id, _) => orders.FindAsync(id);
}

public sealed class CountingDecorator(CallCounter counter) : FunctionDecorator
{
    public override Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
    {
        counter.Calls++;
        return next();
    }
}

// 3. MediatR: a request, its handler, a pipeline behaviour.

public sealed record GetOrderRequest(int Id) : MediatR.IRequest<Order>;

public sealed class GetOrderRequestHandler(OrderRepository orders) : MediatR.IRequestHandler<GetOrderRequest, Order>
{
    public Task<Order> Handle(GetOrderRequest request, CancellationToken cancellationToken) => orders.FindAsync(request.Id);
}

public sealed class CountingBehavior<TRequest, TResponse>(CallCounter counter) : MediatR.IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    public Task<TResponse> Handle(TRequest request, MediatR.RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
    {
        counter.Calls++;
        return next();
    }
}

// 4. Mediator: the same, with its source generator.

public sealed record GetOrderMessage(int Id) : Mediator.IRequest<Order>;

public sealed class GetOrderMessageHandler(OrderRepository orders) : Mediator.IRequestHandler<GetOrderMessage, Order>
{
    public ValueTask<Order> Handle(GetOrderMessage request, CancellationToken cancellationToken) => orders.FindValueAsync(request.Id);
}

public sealed class CountingPipeline<TMessage, TResponse>(CallCounter counter) : Mediator.IPipelineBehavior<TMessage, TResponse>
    where TMessage : Mediator.IMessage
{
    public ValueTask<TResponse> Handle(TMessage message, Mediator.MessageHandlerDelegate<TMessage, TResponse> next, CancellationToken cancellationToken)
    {
        counter.Calls++;
        return next(message, cancellationToken);
    }
}
