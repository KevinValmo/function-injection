using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

/// <summary>
/// Marks a static factory method: the source generator registers the delegate it returns, with the
/// method's parameters as dependencies, in the registration of the project (<c>AddFunctions</c>, or the
/// method marked with <see cref="FunctionRegistrationsAttribute"/>).
/// </summary>
/// <param name="typeArguments">
/// For a generic factory method, the type arguments to register it with. Repeat the attribute to
/// register it for more than one set of types.
/// </param>
/// <example>
/// <code>
/// [Function]
/// public static GetOrderById GetOrderById(IOrderRepository orders) => orders.GetAsync;
///
/// [Function(typeof(Order))]
/// [Function(typeof(Invoice))]
/// public static Archive&lt;T&gt; Archive&lt;T&gt;(IStore store) where T : IDocument => ...
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = false)]
public sealed class FunctionAttribute(params Type[] typeArguments) : Attribute
{
    /// <summary>The type arguments of a generic factory method; empty for one that is not generic.</summary>
    public Type[] TypeArguments { get; } = typeArguments;

    /// <summary>The lifetime of the function: <see cref="ServiceLifetime.Scoped"/> unless another is given.</summary>
    public ServiceLifetime Lifetime { get; set; } = ServiceLifetime.Scoped;
}
