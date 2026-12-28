using System.Diagnostics.CodeAnalysis;

namespace FunctionInjection;

/// <summary>
/// Behaviour around the calls of many functions at once, whatever their signature: logging, tracing,
/// timing, a transaction. Registered with
/// <see cref="FunctionDecoratorServiceCollectionExtensions.AddFunctionDecorator{TDecorator}"/>; it applies to
/// the functions marked with <see cref="FunctionAttribute"/> and to those registered by hand.
/// </summary>
/// <remarks>
/// A function that returns a <see cref="Task"/>, a <see cref="Task{TResult}"/> or a value task goes
/// through <see cref="InvokeAsync{TResult}"/>; any other goes through <see cref="Invoke{TResult}"/>.
/// A function without a result has <see cref="NoResult"/> as its result. Both methods call the function
/// and do nothing else unless they are overridden.
/// </remarks>
public abstract class FunctionDecorator
{
    /// <summary>Runs around one call of a function that is not asynchronous.</summary>
    /// <typeparam name="TResult">What the function returns, or <see cref="NoResult"/>.</typeparam>
    /// <param name="invocation">The function and the arguments of the call.</param>
    /// <param name="next">The rest of the call: the next decorator, or the function.</param>
    [SuppressMessage("Naming", "CA1716", Justification = "next is the name ASP.NET Core and the mediators give the rest of a pipeline.")]
    public virtual TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return next();
    }

    /// <summary>Runs around one call of a function that returns a task or a value task.</summary>
    /// <typeparam name="TResult">What the task gives, or <see cref="NoResult"/>.</typeparam>
    /// <param name="invocation">The function and the arguments of the call.</param>
    /// <param name="next">The rest of the call: the next decorator, or the function.</param>
    [SuppressMessage("Naming", "CA1716", Justification = "next is the name ASP.NET Core and the mediators give the rest of a pipeline.")]
    public virtual Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
    {
        ArgumentNullException.ThrowIfNull(next);
        return next();
    }
}

/// <summary>The result of a function that returns nothing, as a decorator sees it.</summary>
public readonly record struct NoResult;

/// <summary>One call of a function, as a decorator sees it.</summary>
public sealed class FunctionInvocation
{
    private readonly Func<object?[]> readArguments;
    private object?[]? arguments;

    internal FunctionInvocation(FunctionMetadata function, IServiceProvider services, Func<object?[]> readArguments)
    {
        Function = function;
        Services = services;
        this.readArguments = readArguments;
    }

    /// <summary>The catalog entry of the function: name, description, tags, lifetime.</summary>
    public FunctionMetadata Function { get; }

    /// <summary>The services the function was created with: the scope of the request, for a scoped function.</summary>
    public IServiceProvider Services { get; }

    /// <summary>The arguments of the call, in the order of the delegate. Boxed only when read.</summary>
    public IReadOnlyList<object?> Arguments => arguments ??= readArguments();
}
