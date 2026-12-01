using System.Reflection;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.AI;

/// <summary>The functions of the catalog as tools for a chat client of <c>Microsoft.Extensions.AI</c>.</summary>
public static class FunctionToolExtensions
{
    /// <summary>
    /// The functions the filter accepts, as tools a model can call: the name and the description are the
    /// ones of the catalog, the parameters the ones of the delegate.
    /// </summary>
    /// <remarks>
    /// A tool finds its function when it is called, in the services of the call
    /// (<see cref="AIFunctionArguments.Services"/>) or, when the caller gives none, in the services the
    /// tools were made from: a scoped function needs one of the two to be a scope.
    /// </remarks>
    /// <param name="services">The services that hold the function catalog.</param>
    /// <param name="filter">Which functions to offer. There is no default: a tool is something a model can do.</param>
    /// <param name="configure">Changes the options of a tool before it is made, for example its name.</param>
    public static IReadOnlyList<AIFunction> GetFunctionTools(
        this IServiceProvider services,
        Func<FunctionMetadata, bool> filter,
        Action<FunctionMetadata, AIFunctionFactoryOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(filter);

        // The catalog is registered by the first function: without it there are no tools.
        var catalog = services.GetService<IFunctionCatalog>();
        if (catalog is null)
        {
            return [];
        }

        var tools = new List<AIFunction>();
        foreach (var function in catalog.Functions.Where(filter))
        {
            var options = new AIFunctionFactoryOptions
            {
                Name = FunctionToolName.For(function),
                Description = function.Description,
            };
            configure?.Invoke(function, options);

            var delegateType = function.DelegateType;
            tools.Add(AIFunctionFactory.Create(
                FunctionToolName.InvokeMethod(delegateType),
                arguments => (arguments.Services ?? services).GetRequiredService(delegateType),
                options));
        }

        return tools;
    }
}

/// <summary>How a function of the catalog is offered as a tool.</summary>
public static class FunctionToolName
{
    private const int MaxLength = 64;

    /// <summary>
    /// The name of the function as models accept it: letters, digits, <c>_</c> and <c>-</c>, at most 64
    /// characters. <c>orders.get-by-id</c> becomes <c>orders_get-by-id</c>.
    /// </summary>
    /// <param name="function">The catalog entry of the function.</param>
    public static string For(FunctionMetadata function)
    {
        ArgumentNullException.ThrowIfNull(function);

        var name = string.Concat(function.Name.Select(static character =>
            char.IsAsciiLetterOrDigit(character) || character is '_' or '-' ? character : '_')).Trim('_');
        return name.Length > MaxLength ? name[..MaxLength] : name;
    }

    // The method a tool calls: the one every delegate type has.
    internal static MethodInfo InvokeMethod(Type delegateType)
    {
        ArgumentNullException.ThrowIfNull(delegateType);

        return delegateType.GetMethod("Invoke")
            ?? throw new ArgumentException($"'{delegateType.FullName}' is not a delegate type.", nameof(delegateType));
    }
}
