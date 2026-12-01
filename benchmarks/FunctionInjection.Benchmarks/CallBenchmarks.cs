using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Benchmarks;

/// <summary>
/// One call, with what it calls already resolved in the scope: what an operation costs each time it is used.
/// With behaviours, each way has one in front that counts the calls.
/// </summary>
[MemoryDiagnoser]
public class CallBenchmarks
{
    private ServiceProvider provider = null!;
    private IServiceScope scope = null!;
    private IOrderService service = null!;
    private GetOrder getOrder = null!;
    private MediatR.ISender mediatR = null!;
    private Mediator.ISender mediator = null!;

    [Params(false, true)]
    public bool Behaviors { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        provider = Services.Build(Behaviors);
        Services.Check(provider, Behaviors);

        scope = provider.CreateScope();
        service = scope.ServiceProvider.GetRequiredService<IOrderService>();
        getOrder = scope.ServiceProvider.GetRequiredService<GetOrder>();
        mediatR = scope.ServiceProvider.GetRequiredService<MediatR.ISender>();
        mediator = scope.ServiceProvider.GetRequiredService<Mediator.ISender>();
    }

    [GlobalCleanup]
    public void Cleanup()
    {
        scope.Dispose();
        provider.Dispose();
    }

    [Benchmark(Baseline = true)]
    public Task<Order> Interface() => service.GetAsync(42, CancellationToken.None);

    [Benchmark]
    public Task<Order> Function() => getOrder(42, CancellationToken.None);

    [Benchmark]
    public Task<Order> MediatR() => mediatR.Send(new GetOrderRequest(42), CancellationToken.None);

    [Benchmark]
    public ValueTask<Order> Mediator() => mediator.Send(new GetOrderMessage(42), CancellationToken.None);
}
