namespace FunctionInjection;

/// <summary>
/// The name, the description and the tags of a function, on its delegate type. The settings of a function
/// registered by hand (<see cref="FunctionRegistrationBuilder{TFunction}.WithName"/> and the others) override them.
/// </summary>
/// <example>
/// <code>
/// [FunctionMetadata(Name = "orders.get-by-id", Description = "Gets an order by ID.", Tags = ["orders", "read"])]
/// public delegate Task&lt;Order?&gt; GetOrderById(Guid id, CancellationToken cancellationToken);
/// </code>
/// </example>
[AttributeUsage(AttributeTargets.Delegate, AllowMultiple = false, Inherited = false)]
public sealed class FunctionMetadataAttribute : Attribute
{
    /// <summary>The name of the function in the catalog; the name of the delegate type when it is not given.</summary>
    public string? Name { get; set; }

    /// <summary>What the function does, for people and for models.</summary>
    public string? Description { get; set; }

    /// <summary>Tags to choose functions by, in filters: trimmed, without duplicates ignoring case.</summary>
    public string[] Tags { get; set; } = [];
}
