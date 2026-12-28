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

    /// <summary>
    /// Gives the wrapper of a function registered by hand, the same that <see cref="Add"/> takes for a generated
    /// one: the source generator writes it for each delegate type the project names in a call to
    /// <c>AddFunction</c>, and a module initializer passes it here before any code of the project runs.
    /// </summary>
    public static void AddWrapper<TFunction>(Func<TFunction, FunctionPipeline, TFunction> intercept)
        where TFunction : Delegate
    {
        ArgumentNullException.ThrowIfNull(intercept);
        Wrapper<TFunction>.Intercept = intercept;
    }

    // Null when no project names the delegate type in a call to AddFunction, or a lambda cannot have its signature.
    internal static Func<TFunction, FunctionPipeline, TFunction>? FindWrapper<TFunction>()
        where TFunction : Delegate =>
        Wrapper<TFunction>.Intercept;

    // One field for each delegate type. Two projects that register the same one write the same wrapper.
    private static class Wrapper<TFunction> where TFunction : Delegate
    {
        public static Func<TFunction, FunctionPipeline, TFunction>? Intercept { get; set; }
    }

    // The assemblies whose functions are in the collection: a service of its own, found again by the next call.
    private sealed class RegisteredAssemblies
    {
        public HashSet<Assembly> Assemblies { get; } = [];
    }
}
