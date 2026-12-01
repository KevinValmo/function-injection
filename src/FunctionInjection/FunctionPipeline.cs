using System.ComponentModel;

namespace FunctionInjection;

/// <summary>
/// The decorators of one function, in front of it. The source generator writes a wrapper with the
/// signature of the function that sends every call through here: one method for each kind of result.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public sealed class FunctionPipeline
{
    private readonly FunctionMetadata function;
    private readonly IServiceProvider services;
    private readonly FunctionDecorator[] decorators;

    internal FunctionPipeline(FunctionMetadata function, IServiceProvider services, FunctionDecorator[] decorators)
    {
        this.function = function;
        this.services = services;
        this.decorators = decorators;
    }

    /// <summary>A call of a function with a result that is not a task.</summary>
    public TResult Invoke<TResult>(Func<TResult> next, Func<object?[]> arguments) =>
        Run(decorators.Length - 1, new FunctionInvocation(function, services, arguments), next);

    /// <summary>A call of a function without a result.</summary>
    public void InvokeVoid(Action next, Func<object?[]> arguments) =>
        Invoke<NoResult>(
            () =>
            {
                next();
                return default;
            },
            arguments);

    /// <summary>A call of a function that returns a <see cref="Task{TResult}"/>.</summary>
    public Task<TResult> InvokeTaskOf<TResult>(Func<Task<TResult>> next, Func<object?[]> arguments) =>
        RunAsync(decorators.Length - 1, new FunctionInvocation(function, services, arguments), next);

    /// <summary>A call of a function that returns a <see cref="Task"/>.</summary>
    public Task InvokeTask(Func<Task> next, Func<object?[]> arguments) =>
        InvokeTaskOf<NoResult>(
            async () =>
            {
                await next().ConfigureAwait(false);
                return default;
            },
            arguments);

    /// <summary>A call of a function that returns a <see cref="ValueTask{TResult}"/>.</summary>
    public ValueTask<TResult> InvokeValueTaskOf<TResult>(Func<ValueTask<TResult>> next, Func<object?[]> arguments) =>
        new(InvokeTaskOf(() => next().AsTask(), arguments));

    /// <summary>A call of a function that returns a <see cref="ValueTask"/>.</summary>
    public ValueTask InvokeValueTask(Func<ValueTask> next, Func<object?[]> arguments) =>
        new(InvokeTask(() => next().AsTask(), arguments));

    // The last decorator added is the outermost, as with Decorate on a single function. The innermost one
    // gets the function itself as its next step: no step of its own to allocate, for one decorator none at all.
    // The steps are made in methods of their own: a lambda in Run would allocate its closure on every call.
    private TResult Run<TResult>(int index, FunctionInvocation invocation, Func<TResult> next) => index switch
    {
        < 0 => next(),
        0 => decorators[0].Invoke(invocation, next),
        _ => decorators[index].Invoke(invocation, Step(index - 1, invocation, next)),
    };

    private Task<TResult> RunAsync<TResult>(int index, FunctionInvocation invocation, Func<Task<TResult>> next) => index switch
    {
        < 0 => next(),
        0 => decorators[0].InvokeAsync(invocation, next),
        _ => decorators[index].InvokeAsync(invocation, StepAsync(index - 1, invocation, next)),
    };

    private Func<TResult> Step<TResult>(int index, FunctionInvocation invocation, Func<TResult> next) =>
        () => Run(index, invocation, next);

    private Func<Task<TResult>> StepAsync<TResult>(int index, FunctionInvocation invocation, Func<Task<TResult>> next) =>
        () => RunAsync(index, invocation, next);
}
