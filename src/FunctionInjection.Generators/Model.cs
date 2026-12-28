using System.Collections;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

namespace FunctionInjection.Generators;

// The incremental pipeline compares these values to decide what to run again: no symbols, only data.

/// <summary>One registration: a factory method closed over one set of type arguments.</summary>
internal sealed record FunctionModel(
    string DelegateType,
    string Name,
    string Factory,
    EquatableArray<string> Dependencies,
    string? Intercept,
    string Lifetime,
    LocationInfo? Location);

/// <summary>The wrapper of a function registered by hand, with a call to AddFunction.</summary>
internal sealed record WrapperModel(string DelegateType, string Intercept);

internal sealed record DiagnosticInfo(DiagnosticDescriptor Descriptor, LocationInfo? Location, EquatableArray<string> Arguments)
{
    public Diagnostic ToDiagnostic() =>
        Diagnostic.Create(Descriptor, Location?.ToLocation(), [.. Arguments]);
}

/// <summary>What one [Function] attribute gives: a registration, or the reason why not.</summary>
internal sealed record ParseResult(FunctionModel? Function, DiagnosticInfo? Diagnostic);

/// <summary>
/// A partial method marked with [FunctionRegistrations], whose body the generator writes: the declaration
/// of its class and its signature, as the project wrote them.
/// </summary>
internal sealed record RegistrationMethodModel(
    string DisplayName,
    string? Namespace,
    string ContainingType,
    string TypeDeclaration,
    string Signature,
    string Parameter,
    bool ReturnsServices,
    LocationInfo? Location);

/// <summary>What one [FunctionRegistrations] attribute gives: the method, or the reason why not.</summary>
internal sealed record RegistrationMethodResult(RegistrationMethodModel? Method, DiagnosticInfo? Diagnostic);

internal sealed record LocationInfo(string FilePath, TextSpan TextSpan, LinePositionSpan LineSpan)
{
    public Location ToLocation() => Location.Create(FilePath, TextSpan, LineSpan);

    public static LocationInfo? From(Location? location) =>
        location?.SourceTree is null
            ? null
            : new LocationInfo(location.SourceTree.FilePath, location.SourceSpan, location.GetLineSpan().Span);
}

/// <summary>An immutable array that is equal to another with the same items.</summary>
internal readonly struct EquatableArray<T>(ImmutableArray<T> items) : IEquatable<EquatableArray<T>>, IEnumerable<T>
    where T : IEquatable<T>
{
    private readonly ImmutableArray<T> items = items;

    private ImmutableArray<T> Items => items.IsDefault ? ImmutableArray<T>.Empty : items;

    public int Count => Items.Length;

    public bool Equals(EquatableArray<T> other) => Items.AsSpan().SequenceEqual(other.Items.AsSpan());

    public override bool Equals(object? obj) => obj is EquatableArray<T> other && Equals(other);

    public override int GetHashCode()
    {
        var hash = 17;
        foreach (var item in Items)
        {
            hash = unchecked((hash * 31) + (item?.GetHashCode() ?? 0));
        }

        return hash;
    }

    public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)Items).GetEnumerator();

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
