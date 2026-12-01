using System.ComponentModel;
using System.Reflection;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

/// <summary>What the registrations written by the source generator call: not meant to be called by hand.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class GeneratedFunctions
{
    /// <summary>
    /// Records that the functions of an assembly are being registered, and returns false when they already
    /// are: two projects that both need a third one can both call its registration.
    /// </summary>
    public static bool TryAddAssembly(IServiceCollection services, Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(assembly);

        var registered = services
            .FirstOrDefault(descriptor => descriptor.ServiceType == typeof(RegisteredAssemblies))?
            .ImplementationInstance as RegisteredAssemblies;
        if (registered is null)
        {
            registered = new RegisteredAssemblies();
            services.AddSingleton(registered);
        }

        return registered.Assemblies.Add(assembly);
    }

    /// <summary>
    /// Registers one factory marked with <see cref="FunctionAttribute"/>: any number of dependencies, each
    /// one resolved through the given <see cref="FunctionDependencies"/> and listed in the catalog. The
    /// wrapper has the signature of the function and sends its calls through the decorators added with
    /// <c>AddFunctionDecorator</c>; it is null for a signature a lambda cannot have (ref parameters, ref structs).
    /// </summary>
    public static FunctionRegistrationBuilder<TFunction> Add<TFunction>(
        IServiceCollection services,
        Func<FunctionDependencies, TFunction> factory,
        Func<TFunction, FunctionPipeline, TFunction>? intercept,
        ServiceLifetime lifetime,
        params Type[] dependencies)
        where TFunction : Delegate =>
        FunctionServiceCollectionExtensions.AddGeneratedFunction(services, factory, intercept, lifetime, dependencies);

    // The assemblies whose functions are in the collection: a service of its own, found again by the next call.
    private sealed class RegisteredAssemblies
    {
        public HashSet<Assembly> Assemblies { get; } = [];
    }
}
