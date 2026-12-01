using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Benchmarks;

internal static class Services
{
    /// <summary>
    /// The four ways side by side, as an application would register them; with behaviours, each way gets one
    /// that counts the calls. The repository is scoped, so every way creates its handler in the scope.
    /// </summary>
    public static ServiceProvider Build(bool withBehaviors)
    {
        var services = new ServiceCollection();
        services.AddScoped<OrderRepository>();
        services.AddSingleton<CallCounter>();

        if (withBehaviors)
        {
            services.AddScoped<OrderService>();
            services.AddScoped<IOrderService>(provider => new CountingOrderService(
                provider.GetRequiredService<OrderService>(),
                provider.GetRequiredService<CallCounter>()));
        }
        else
        {
            services.AddScoped<IOrderService, OrderService>();
        }

        services.AddFunctions();

        services.AddMediatR(configuration =>
        {
            configuration.RegisterServicesFromAssemblyContaining<GetOrderRequestHandler>();
            if (withBehaviors)
            {
                configuration.AddOpenBehavior(typeof(CountingBehavior<,>));
            }
        });

        services.AddMediator((Mediator.MediatorOptions options) =>
        {
            options.ServiceLifetime = ServiceLifetime.Scoped;
        });

        if (withBehaviors)
        {
            services.AddFunctionDecorator<CountingDecorator>();
            services.AddScoped(typeof(Mediator.IPipelineBehavior<,>), typeof(CountingPipeline<,>));
        }

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateScopes = true, ValidateOnBuild = true });
    }

    /// <summary>Calls each way once and checks the result and, with behaviours, that each behaviour ran.</summary>
    public static void Check(IServiceProvider provider, bool withBehaviors)
    {
        using var scope = provider.CreateScope();
        var services = scope.ServiceProvider;
        var counter = services.GetRequiredService<CallCounter>();
        var before = counter.Calls;

        Order[] orders =
        [
            services.GetRequiredService<IOrderService>().GetAsync(42, default).GetAwaiter().GetResult(),
            services.GetRequiredService<GetOrder>()(42, default).GetAwaiter().GetResult(),
            services.GetRequiredService<MediatR.ISender>().Send(new GetOrderRequest(42)).GetAwaiter().GetResult(),
            services.GetRequiredService<Mediator.ISender>().Send(new GetOrderMessage(42)).GetAwaiter().GetResult(),
        ];

        if (orders.Any(order => order.Id != 42))
        {
            throw new InvalidOperationException("A way did not return the order.");
        }

        var expected = withBehaviors ? 4 : 0;
        if (counter.Calls - before != expected)
        {
            throw new InvalidOperationException($"{counter.Calls - before} behaviours ran instead of {expected}.");
        }
    }
}
