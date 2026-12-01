using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

/// <summary>
/// The settings of one function registered by hand: name, description, tags, lifetime and decorators.
/// They can change until the function is first resolved or the catalog is built; after that they throw.
/// </summary>
/// <typeparam name="TFunction">The delegate type of the function.</typeparam>
public sealed class FunctionRegistrationBuilder<TFunction> where TFunction : Delegate
{
    private readonly FunctionRegistration registration;
    private ServiceDescriptor descriptor;

    internal FunctionRegistrationBuilder(IServiceCollection services, FunctionRegistration registration, ServiceDescriptor descriptor)
    {
        Services = services;
        this.registration = registration;
        this.descriptor = descriptor;
    }

    /// <summary>The services the function is registered in.</summary>
    public IServiceCollection Services { get; }

    /// <summary>Gives the function its name in the catalog, in place of the one of its delegate type.</summary>
    /// <exception cref="InvalidOperationException">The function has been resolved or the catalog built.</exception>
    public FunctionRegistrationBuilder<TFunction> WithName(string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        registration.UpdateMetadata(metadata => metadata with { Name = name.Trim() });
        return this;
    }

    /// <summary>Says what the function does, for people and for models.</summary>
    /// <exception cref="InvalidOperationException">The function has been resolved or the catalog built.</exception>
    public FunctionRegistrationBuilder<TFunction> WithDescription(string description)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(description);
        registration.UpdateMetadata(metadata => metadata with { Description = description.Trim() });
        return this;
    }

    /// <summary>Replaces the tags of the function: trimmed, without duplicates ignoring case.</summary>
    /// <exception cref="ArgumentException">A tag is null or whitespace.</exception>
    /// <exception cref="InvalidOperationException">The function has been resolved or the catalog built.</exception>
    public FunctionRegistrationBuilder<TFunction> WithTags(params string[] tags)
    {
        ArgumentNullException.ThrowIfNull(tags);
        var normalized = FunctionRegistration.NormalizeTags(tags);
        registration.UpdateMetadata(metadata => metadata with { Tags = normalized });
        return this;
    }

    /// <summary>
    /// Changes the lifetime of the function, <see cref="ServiceLifetime.Scoped"/> unless set: before the
    /// service provider is built, as with any registration.
    /// </summary>
    /// <exception cref="InvalidOperationException">
    /// The function has been resolved or the catalog built, or its registration was replaced.
    /// </exception>
    public FunctionRegistrationBuilder<TFunction> WithLifetime(ServiceLifetime lifetime)
    {
        if (!Enum.IsDefined(lifetime))
        {
            throw new ArgumentOutOfRangeException(nameof(lifetime), lifetime, "The lifetime is not one of ServiceLifetime.");
        }

        var index = Services.IndexOf(descriptor);
        if (index < 0)
        {
            throw new InvalidOperationException(
                $"The registration of function '{registration.Metadata.Name}' was replaced: its lifetime cannot change.");
        }

        registration.UpdateMetadata(metadata => metadata with { Lifetime = lifetime });
        descriptor = ServiceDescriptor.Describe(typeof(TFunction), descriptor.ImplementationFactory!, lifetime);
        Services[index] = descriptor;
        return this;
    }

    /// <summary>
    /// Wraps the function without changing its type, so that every caller gets the wrapped version.
    /// Decorators wrap in the order they are added: the last one runs first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The function has been resolved or the catalog built.</exception>
    public FunctionRegistrationBuilder<TFunction> Decorate(Func<TFunction, TFunction> decorator)
    {
        ArgumentNullException.ThrowIfNull(decorator);
        return Decorate((inner, _) => decorator(inner));
    }

    /// <summary>
    /// Wraps the function without changing its type, with the services it is created with.
    /// Decorators wrap in the order they are added: the last one runs first.
    /// </summary>
    /// <exception cref="InvalidOperationException">The function has been resolved or the catalog built.</exception>
    public FunctionRegistrationBuilder<TFunction> Decorate(Func<TFunction, IServiceProvider, TFunction> decorator)
    {
        ArgumentNullException.ThrowIfNull(decorator);
        registration.AddDecorator((inner, serviceProvider) => decorator((TFunction)inner, serviceProvider));
        return this;
    }
}
