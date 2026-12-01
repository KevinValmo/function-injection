using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

/// <summary>Checks on the functions of a built service provider.</summary>
public static class FunctionServiceProviderExtensions
{
    /// <summary>
    /// Creates every registered function once, in a scope of its own, and reports all the failures together.
    /// It runs the factories and the decorators: singleton functions are created for good, scoped and
    /// transient ones are discarded with the scope.
    /// </summary>
    /// <param name="serviceProvider">The services the functions are registered in.</param>
    /// <exception cref="AggregateException">Some functions cannot be created: one inner exception for each.</exception>
    public static void ValidateFunctions(this IServiceProvider serviceProvider)
    {
        ArgumentNullException.ThrowIfNull(serviceProvider);

        // The catalog is registered by the first AddFunction: without it there is nothing to validate.
        var catalog = serviceProvider.GetService<IFunctionCatalog>();
        if (catalog is null)
        {
            return;
        }

        using var scope = serviceProvider.CreateScope();
        var failures = new List<Exception>();
        foreach (var function in catalog.Functions)
        {
            try
            {
                scope.ServiceProvider.GetRequiredService(function.DelegateType);
            }
            catch (Exception exception)
            {
                failures.Add(new InvalidOperationException(
                    $"Function '{function.Name}' ({function.DelegateType.FullName}) cannot be created.",
                    exception));
            }
        }

        if (failures.Count > 0)
        {
            throw new AggregateException("Some functions cannot be created.", failures);
        }
    }
}
