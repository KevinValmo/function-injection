using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

/// <summary>
/// The entry of one function in the catalog: what it is, what it is called, what it needs. Decorators
/// read it in <see cref="FunctionInvocation.Function"/>, and filters choose by it.
/// </summary>
/// <remarks>
/// The library makes one for each registration. Properties may be added in later versions, never as
/// required ones: a test can build an entry with an object initializer and keep compiling.
/// </remarks>
public sealed record FunctionMetadata
{
    /// <summary>The delegate type of the function, which is also its service type.</summary>
    public required Type DelegateType { get; init; }

    /// <summary>
    /// The name of the function, unique in the catalog: the one of <see cref="FunctionMetadataAttribute"/>
    /// or of <see cref="FunctionRegistrationBuilder{TFunction}.WithName"/>, else the name of the delegate type.
    /// </summary>
    public required string Name { get; init; }

    /// <summary>What the function does, for people and for models; null when nothing describes it.</summary>
    public string? Description { get; init; }

    /// <summary>The tags of the function, trimmed and without duplicates ignoring case.</summary>
    public IReadOnlyList<string> Tags { get; init; } = [];

    /// <summary>The lifetime of the function in the container.</summary>
    public ServiceLifetime Lifetime { get; init; } = ServiceLifetime.Scoped;

    /// <summary>
    /// The types the factory asks for, in order: only <see cref="IServiceProvider"/> when the factory
    /// resolves its dependencies itself.
    /// </summary>
    public IReadOnlyList<Type> Dependencies { get; init; } = [];
}
