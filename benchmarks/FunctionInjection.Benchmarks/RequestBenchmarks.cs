using BenchmarkDotNet.Attributes;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Benchmarks;

/// <summary>
/// A whole request: a scope, what the endpoint asks for resolved in it, one call, the scope disposed. What a
/// web request pays for the operation, from the container to the result.
/// </summary>
[MemoryDiagnoser]
public class RequestBenchmarks
{
    private ServiceProvider provider = null!;

    [Params(false, true)]
    public bool Behaviors { get; set; }

    [GlobalSetup]
    public void Setup()
    {
        provider = Services.Build(Behaviors);
        Services.Check(provider, Behaviors);
    }

    [GlobalCleanup]
    public void Cleanup() => provider.Dispose();

    [Benchmark(Baseline = true)]
    public Order Interface()
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<IOrderService>().GetAsync(42, CancellationToken.None).GetAwaiter().GetResult();
    }

    [Benchmark]
    public Order Function()
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<GetOrder>()(42, CancellationToken.None).GetAwaiter().GetResult();
    }

    [Benchmark]
    public Order MediatR()
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<MediatR.ISender>().Send(new GetOrderRequest(42), CancellationToken.None).GetAwaiter().GetResult();
    }

    [Benchmark]
    public Order Mediator()
    {
        using var scope = provider.CreateScope();
        return scope.ServiceProvider.GetRequiredService<Mediator.ISender>().Send(new GetOrderMessage(42), CancellationToken.None).GetAwaiter().GetResult();
    }
}
