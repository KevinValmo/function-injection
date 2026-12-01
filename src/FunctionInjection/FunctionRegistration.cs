using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection;

internal sealed class FunctionRegistration(
    FunctionMetadata metadata,
    Func<Delegate, FunctionPipeline, Delegate>? intercept = null)
{
    private readonly List<Func<Delegate, IServiceProvider, Delegate>> decorators = [];
    private FunctionDecoratorRegistration[]? sharedDecorators;
    private bool frozen;

    public FunctionMetadata Metadata { get; private set; } = metadata;

    // The decorators added with AddFunctionDecorator, in front of the function and of its own decorators.
    // They need the wrapper the source generator writes: without it the function is left as it is.
    public Delegate DecorateShared(Delegate function, IServiceProvider serviceProvider)
    {
        if (intercept is null)
        {
            return function;
        }

        // The same for every instance of the function: found once, when the metadata no longer change.
        sharedDecorators ??= [.. serviceProvider.GetServices<FunctionDecoratorRegistration>().Where(decorator => decorator.AppliesTo(Metadata))];
        if (sharedDecorators.Length == 0)
        {
            return function;
        }

        // Created with the function, from the same services: a loop, as on every resolution of the function.
        var decorators = new FunctionDecorator[sharedDecorators.Length];
        for (var index = 0; index < decorators.Length; index++)
        {
            decorators[index] = sharedDecorators[index].Create(serviceProvider);
        }

        var pipeline = new FunctionPipeline(Metadata, serviceProvider, decorators);
        return intercept(function, pipeline)
            ?? throw new InvalidOperationException($"The wrapper of function '{Metadata.Name}' returned null.");
    }

    // Called when the function is created or the catalog reads the metadata: a later change would not be seen.
    public FunctionMetadata Freeze()
    {
        frozen = true;
        return Metadata;
    }

    public void UpdateMetadata(Func<FunctionMetadata, FunctionMetadata> update)
    {
        ThrowIfFrozen();
        Metadata = update(Metadata);
    }

    public void AddDecorator(Func<Delegate, IServiceProvider, Delegate> decorator)
    {
        ThrowIfFrozen();
        decorators.Add(decorator);
    }

    // Decorators wrap in the order they were added: the last one is the outermost. A loop, with nothing
    // allocated when there are none: this runs on every resolution of the function.
    public Delegate Decorate(Delegate function, IServiceProvider serviceProvider)
    {
        foreach (var decorator in decorators)
        {
            function = decorator(function, serviceProvider)
                ?? throw new InvalidOperationException($"A decorator returned null for function '{Metadata.Name}'.");
        }

        return function;
    }

    public static IReadOnlyList<string> NormalizeTags(IEnumerable<string> tags) =>
        Array.AsReadOnly(tags
            .Select(static tag => string.IsNullOrWhiteSpace(tag)
                ? throw new ArgumentException("Tags cannot be null or whitespace.", nameof(tags))
                : tag.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray());

    private void ThrowIfFrozen()
    {
        if (frozen)
        {
            throw new InvalidOperationException(
                $"The function '{Metadata.Name}' cannot change after it has been resolved or the function catalog has been built.");
        }
    }
}
