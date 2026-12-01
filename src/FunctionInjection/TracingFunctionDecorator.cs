using System.Diagnostics;

namespace FunctionInjection;

/// <summary>
/// One span for each call of a function, named after it, with its tags; a call that throws is marked
/// as an error. OpenTelemetry collects them with <c>AddSource(TracingFunctionDecorator.ActivitySourceName)</c>.
/// </summary>
public sealed class TracingFunctionDecorator : FunctionDecorator
{
    /// <summary>The name of the activity source of the spans, for OpenTelemetry's <c>AddSource</c>.</summary>
    public const string ActivitySourceName = "FunctionInjection";

    private static readonly ActivitySource Source = new(ActivitySourceName);

    /// <inheritdoc/>
    public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(next);

        using var activity = Start(invocation);
        try
        {
            return next();
        }
        catch (Exception exception)
        {
            Fail(activity, exception);
            throw;
        }
    }

    /// <inheritdoc/>
    public override async Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(next);

        using var activity = Start(invocation);
        try
        {
            return await next().ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            Fail(activity, exception);
            throw;
        }
    }

    // Null when nobody listens: the call then costs nothing more.
    private static Activity? Start(FunctionInvocation invocation)
    {
        var activity = Source.StartActivity(invocation.Function.Name);
        if (activity is { IsAllDataRequested: true })
        {
            activity.SetTag("function.name", invocation.Function.Name);
            if (invocation.Function.Tags.Count > 0)
            {
                activity.SetTag("function.tags", string.Join(",", invocation.Function.Tags));
            }
        }

        return activity;
    }

    private static void Fail(Activity? activity, Exception exception)
    {
        activity?.SetStatus(ActivityStatusCode.Error, exception.Message);
        activity?.AddException(exception);
    }
}
