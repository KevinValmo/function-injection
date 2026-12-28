using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FunctionInjection;

/// <summary>Registers decorators that apply to many functions at once, and the two that come with the library.</summary>
public static class FunctionDecoratorServiceCollectionExtensions
{
    /// <summary>
    /// Puts a decorator in front of every function, generated or registered by hand, or of the ones the
    /// filter accepts. The decorator is a service: it is created with the function, from the same services,
    /// transient unless it is registered otherwise. The last decorator added runs first.
    /// </summary>
    /// <remarks>
    /// The source generator writes the wrapper this needs. A function is left as it is when there is none: a
    /// lambda cannot have its signature (ref parameters, ref structs), or it is registered by hand where the
    /// generator cannot name its delegate type (a type parameter, a private delegate).
    /// </remarks>
    /// <typeparam name="TDecorator">The decorator.</typeparam>
    /// <param name="services">The services the functions are registered in.</param>
    /// <param name="filter">Which functions to decorate; all of them when null.</param>
    public static IServiceCollection AddFunctionDecorator<[DynamicallyAccessedMembers(DynamicallyAccessedMemberTypes.PublicConstructors)] TDecorator>(
        this IServiceCollection services,
        Func<FunctionMetadata, bool>? filter = null)
        where TDecorator : FunctionDecorator
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddTransient<TDecorator>();
        services.AddSingleton(new FunctionDecoratorRegistration(
            filter,
            static provider => provider.GetRequiredService<TDecorator>()));
        return services;
    }

    /// <summary>One span for each call of a function: see <see cref="TracingFunctionDecorator"/>.</summary>
    /// <param name="services">The services the functions are registered in.</param>
    /// <param name="filter">Which functions to trace; all of them when null.</param>
    public static IServiceCollection AddFunctionTracing(
        this IServiceCollection services,
        Func<FunctionMetadata, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<TracingFunctionDecorator>();
        return services.AddFunctionDecorator<TracingFunctionDecorator>(filter);
    }

    /// <summary>
    /// The duration of the calls of each function and the calls in progress: see
    /// <see cref="MetricsFunctionDecorator"/>.
    /// </summary>
    /// <param name="services">The services the functions are registered in.</param>
    /// <param name="filter">Which functions to measure; all of them when null.</param>
    public static IServiceCollection AddFunctionMetrics(
        this IServiceCollection services,
        Func<FunctionMetadata, bool>? filter = null)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<MetricsFunctionDecorator>();
        return services.AddFunctionDecorator<MetricsFunctionDecorator>(filter);
    }
}

internal sealed class FunctionDecoratorRegistration(
    Func<FunctionMetadata, bool>? filter,
    Func<IServiceProvider, FunctionDecorator> create)
{
    public bool AppliesTo(FunctionMetadata function) => filter is null || filter(function);

    public FunctionDecorator Create(IServiceProvider serviceProvider) => create(serviceProvider);
}
