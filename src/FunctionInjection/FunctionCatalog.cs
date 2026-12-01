
namespace FunctionInjection;

internal sealed class FunctionCatalog : IFunctionCatalog
{
    public FunctionCatalog(IEnumerable<FunctionRegistration> registrations)
    {
        var functions = registrations
            .Select(registration => registration.Freeze())
            .OrderBy(metadata => metadata.Name, StringComparer.Ordinal)
            .ToArray();

        var duplicate = functions
            .GroupBy(metadata => metadata.Name, StringComparer.Ordinal)
            .FirstOrDefault(group => group.Count() > 1);
        if (duplicate is not null)
        {
            throw new InvalidOperationException(
                $"The function name '{duplicate.Key}' is used by more than one function: " +
                $"{string.Join(", ", duplicate.Select(metadata => metadata.DelegateType))}.");
        }

        Functions = Array.AsReadOnly(functions);
    }

    public IReadOnlyList<FunctionMetadata> Functions { get; }
}
