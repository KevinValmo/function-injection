using System.ComponentModel;

namespace FunctionInjection;

/// <summary>
/// Resolves the dependencies of one function while it is created, for the registrations the source
/// generator writes. A missing dependency is reported with the name of the function that asked for it.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public readonly struct FunctionDependencies
{
    private readonly IServiceProvider serviceProvider;
    private readonly FunctionRegistration registration;

    internal FunctionDependencies(IServiceProvider serviceProvider, FunctionRegistration registration)
    {
        this.serviceProvider = serviceProvider;
        this.registration = registration;
    }

    /// <summary>The dependency of the given type, from the services the function is created with.</summary>
    /// <exception cref="InvalidOperationException">The container has no service of that type.</exception>
    public TDependency Get<TDependency>() where TDependency : notnull =>
        FunctionServiceCollectionExtensions.ResolveDependency<TDependency>(serviceProvider, registration);
}
