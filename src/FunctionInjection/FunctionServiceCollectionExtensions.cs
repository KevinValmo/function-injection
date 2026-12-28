using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace FunctionInjection;

/// <summary>
/// Registers functions by hand: the delegate type, the types of the dependencies and the factory that
/// makes the function from them. A function registered here is scoped unless
/// <see cref="FunctionRegistrationBuilder{TFunction}.WithLifetime"/> says otherwise.
/// </summary>
/// <remarks>
/// The typed overloads go from zero to seven dependencies; a factory with more takes the
/// <see cref="IServiceProvider"/> and resolves them itself. Each delegate type can be registered once.
/// </remarks>
public static class FunctionServiceCollectionExtensions
{
    /// <summary>Registers a function whose factory takes no dependencies.</summary>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TFunction>(
        this IServiceCollection services,
        Func<TFunction> factory)
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [], (_, _) => factory());

    /// <summary>
    /// Registers a function whose factory resolves its dependencies itself, for one with more than seven of
    /// them: the catalog lists <see cref="IServiceProvider"/> as its only dependency.
    /// </summary>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from the services it is created with.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TFunction>(
        this IServiceCollection services,
        Func<IServiceProvider, TFunction> factory)
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(IServiceProvider)], (provider, _) => factory(provider));

    /// <summary>Registers a function whose factory takes one dependency, resolved from the container.</summary>
    /// <typeparam name="TDependency">The dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency, TFunction>(
        this IServiceCollection services,
        Func<TDependency, TFunction> factory)
        where TDependency : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency)], (provider, registration) =>
            factory(ResolveDependency<TDependency>(provider, registration)));

    /// <summary>Registers a function whose factory takes two dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration)));

    /// <summary>Registers a function whose factory takes three dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TDependency3">The third dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TDependency3, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TDependency3, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TDependency3 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration),
                ResolveDependency<TDependency3>(provider, registration)));

    /// <summary>Registers a function whose factory takes four dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TDependency3">The third dependency of the factory.</typeparam>
    /// <typeparam name="TDependency4">The fourth dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TDependency3, TDependency4, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TDependency3, TDependency4, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TDependency3 : notnull
        where TDependency4 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration),
                ResolveDependency<TDependency3>(provider, registration),
                ResolveDependency<TDependency4>(provider, registration)));

    /// <summary>Registers a function whose factory takes five dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TDependency3">The third dependency of the factory.</typeparam>
    /// <typeparam name="TDependency4">The fourth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency5">The fifth dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TDependency3 : notnull
        where TDependency4 : notnull
        where TDependency5 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration),
                ResolveDependency<TDependency3>(provider, registration),
                ResolveDependency<TDependency4>(provider, registration),
                ResolveDependency<TDependency5>(provider, registration)));

    /// <summary>Registers a function whose factory takes six dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TDependency3">The third dependency of the factory.</typeparam>
    /// <typeparam name="TDependency4">The fourth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency5">The fifth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency6">The sixth dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TDependency3 : notnull
        where TDependency4 : notnull
        where TDependency5 : notnull
        where TDependency6 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration),
                ResolveDependency<TDependency3>(provider, registration),
                ResolveDependency<TDependency4>(provider, registration),
                ResolveDependency<TDependency5>(provider, registration),
                ResolveDependency<TDependency6>(provider, registration)));

    /// <summary>Registers a function whose factory takes seven dependencies, resolved from the container.</summary>
    /// <typeparam name="TDependency1">The first dependency of the factory.</typeparam>
    /// <typeparam name="TDependency2">The second dependency of the factory.</typeparam>
    /// <typeparam name="TDependency3">The third dependency of the factory.</typeparam>
    /// <typeparam name="TDependency4">The fourth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency5">The fifth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency6">The sixth dependency of the factory.</typeparam>
    /// <typeparam name="TDependency7">The seventh dependency of the factory.</typeparam>
    /// <typeparam name="TFunction">The delegate type of the function, which is also its service type.</typeparam>
    /// <param name="services">The services to register the function in.</param>
    /// <param name="factory">Makes the function from its dependencies: a static method, an instance method or a lambda.</param>
    /// <returns>The settings of the function: name, description, tags, lifetime, decorators.</returns>
    /// <exception cref="InvalidOperationException">A function of the same type is already registered.</exception>
    public static FunctionRegistrationBuilder<TFunction> AddFunction<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TFunction>(
        this IServiceCollection services,
        Func<TDependency1, TDependency2, TDependency3, TDependency4, TDependency5, TDependency6, TDependency7, TFunction> factory)
        where TDependency1 : notnull
        where TDependency2 : notnull
        where TDependency3 : notnull
        where TDependency4 : notnull
        where TDependency5 : notnull
        where TDependency6 : notnull
        where TDependency7 : notnull
        where TFunction : Delegate =>
        AddFunctionCore(services, factory, [typeof(TDependency1), typeof(TDependency2), typeof(TDependency3), typeof(TDependency4), typeof(TDependency5), typeof(TDependency6), typeof(TDependency7)], (provider, registration) =>
            factory(
                ResolveDependency<TDependency1>(provider, registration),
                ResolveDependency<TDependency2>(provider, registration),
                ResolveDependency<TDependency3>(provider, registration),
                ResolveDependency<TDependency4>(provider, registration),
                ResolveDependency<TDependency5>(provider, registration),
                ResolveDependency<TDependency6>(provider, registration),
                ResolveDependency<TDependency7>(provider, registration)));

    /// <summary>
    /// Puts the given delegate in place of a registered function, decorators included, for tests; the
    /// function keeps its entry in the catalog.
    /// </summary>
    /// <exception cref="InvalidOperationException">No function of that type is registered.</exception>
    public static IServiceCollection ReplaceFunction<TFunction>(
        this IServiceCollection services,
        TFunction function)
        where TFunction : Delegate
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(function);

        var registered = services.FirstOrDefault(descriptor => descriptor.ServiceType == typeof(TFunction))
            ?? throw new InvalidOperationException($"No function of type '{typeof(TFunction).FullName}' is registered.");

        services[services.IndexOf(registered)] = ServiceDescriptor.Singleton(function);
        return services;
    }

    // Behind GeneratedFunctions.Add, what the source generator writes for a factory marked with [Function].
    internal static FunctionRegistrationBuilder<TFunction> AddGeneratedFunction<TFunction>(
        IServiceCollection services,
        Func<FunctionDependencies, TFunction> factory,
        Func<TFunction, FunctionPipeline, TFunction>? intercept,
        ServiceLifetime lifetime,
        params Type[] dependencies)
        where TFunction : Delegate
    {
        ArgumentNullException.ThrowIfNull(factory);
        ArgumentNullException.ThrowIfNull(dependencies);
        return AddFunctionCore(
            services,
            factory,
            [.. dependencies],
            (provider, registration) => factory(new FunctionDependencies(provider, registration)),
            intercept,
            lifetime);
    }

    private static FunctionRegistrationBuilder<TFunction> AddFunctionCore<TFunction>(
        IServiceCollection services,
        Delegate factory,
        Type[] dependencies,
        Func<IServiceProvider, FunctionRegistration, TFunction> factoryInvoker,
        Func<TFunction, FunctionPipeline, TFunction>? intercept = null,
        ServiceLifetime lifetime = ServiceLifetime.Scoped)
        where TFunction : Delegate
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(factory);

        if (factory.GetInvocationList().Length != 1)
        {
            throw new ArgumentException("The function factory must reference exactly one method.", nameof(factory));
        }

        var functionType = typeof(TFunction);
        if (services.Any(descriptor => descriptor.ServiceType == functionType))
        {
            throw new InvalidOperationException($"A function of type '{functionType.FullName}' is already registered.");
        }

        // A function registered by hand comes without its wrapper: the source generator gave it apart.
        intercept ??= GeneratedFunctions.FindWrapper<TFunction>();
        var registration = new FunctionRegistration(
            CreateMetadata<TFunction>(lifetime, dependencies),
            intercept is null ? null : (function, pipeline) => intercept((TFunction)function, pipeline));
        var descriptor = ServiceDescriptor.Describe(
            functionType,
            provider => CreateFunction(factoryInvoker, provider, registration),
            lifetime);
        services.Add(descriptor);
        services.AddSingleton(registration);
        services.TryAddSingleton<IFunctionCatalog, FunctionCatalog>();

        return new FunctionRegistrationBuilder<TFunction>(services, registration, descriptor);
    }

    internal static TDependency ResolveDependency<TDependency>(
        IServiceProvider serviceProvider,
        FunctionRegistration registration)
        where TDependency : notnull
    {
        try
        {
            return serviceProvider.GetRequiredService<TDependency>();
        }
        catch (InvalidOperationException exception)
        {
            throw new InvalidOperationException(
                $"Failed to resolve dependency '{typeof(TDependency).FullName}' while creating function " +
                $"'{registration.Metadata.Name}' ({registration.Metadata.DelegateType.FullName}).",
                exception);
        }
    }

    private static TFunction CreateFunction<TFunction>(
        Func<IServiceProvider, FunctionRegistration, TFunction> factoryInvoker,
        IServiceProvider serviceProvider,
        FunctionRegistration registration)
        where TFunction : Delegate
    {
        registration.Freeze();

        var function = factoryInvoker(serviceProvider, registration)
            ?? throw new InvalidOperationException(
                "Function factory returned null for function " +
                $"'{registration.Metadata.Name}' ({registration.Metadata.DelegateType.FullName}).");

        return (TFunction)registration.DecorateShared(registration.Decorate(function, serviceProvider), serviceProvider);
    }

    private static FunctionMetadata CreateMetadata<TFunction>(ServiceLifetime lifetime, Type[] dependencies)
        where TFunction : Delegate
    {
        var functionType = typeof(TFunction);
        var attribute = functionType.GetCustomAttribute<FunctionMetadataAttribute>();
        var name = attribute?.Name?.Trim();
        var description = attribute?.Description?.Trim();

        return new FunctionMetadata
        {
            DelegateType = functionType,
            Name = string.IsNullOrEmpty(name) ? GetDisplayName(functionType) : name,
            Description = string.IsNullOrEmpty(description) ? null : description,
            Tags = FunctionRegistration.NormalizeTags(attribute?.Tags ?? []),
            Lifetime = lifetime,
            Dependencies = Array.AsReadOnly(dependencies),
        };
    }

    // Func`2 becomes Func<Int32, String>, so that two closed generic delegates do not share a name.
    private static string GetDisplayName(Type type)
    {
        var backtick = type.Name.IndexOf('`', StringComparison.Ordinal);
        return type.IsGenericType && backtick > 0
            ? $"{type.Name[..backtick]}<{string.Join(", ", type.GetGenericArguments().Select(GetDisplayName))}>"
            : type.Name;
    }
}
