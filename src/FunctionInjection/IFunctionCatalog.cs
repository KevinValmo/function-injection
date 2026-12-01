namespace FunctionInjection;

/// <summary>
/// Every registered function, as a service: a singleton, built when it is first resolved. From then on the
/// registrations cannot change.
/// </summary>
public interface IFunctionCatalog
{
    /// <summary>The functions, ordered by name.</summary>
    IReadOnlyList<FunctionMetadata> Functions { get; }
}
