namespace FunctionInjection;

/// <summary>
/// Marks a static partial method whose body the source generator writes: it registers every factory of
/// the project marked with <see cref="FunctionAttribute"/>. The project chooses the name and the
/// accessibility of the method, so that another project can call it; without one, the generator writes
/// an internal <c>AddFunctions</c> instead.
/// </summary>
/// <remarks>
/// The method takes an <see cref="Microsoft.Extensions.DependencyInjection.IServiceCollection"/> and
/// returns it or nothing, in a non-generic class that is not nested. Calling it more than once registers
/// the functions once.
/// </remarks>
/// <example>
/// <code>
/// public static partial class OrderingServices
/// {
///     [FunctionRegistrations]
///     public static partial IServiceCollection AddOrdering(this IServiceCollection services);
/// }
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = false)]
public sealed class FunctionRegistrationsAttribute : Attribute;
