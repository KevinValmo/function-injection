using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace FunctionInjection;

/// <summary>
/// Two metrics for each function: how long its calls take, and how many are in progress.
/// OpenTelemetry collects them with <c>AddMeter(MetricsFunctionDecorator.MeterName)</c>.
/// </summary>
/// <remarks>
/// <c>function.duration</c> is a histogram in seconds, with the name of the function and, for a call
/// that throws, the type of the exception in <c>error.type</c>: the number of calls, the percentiles
/// and the share of errors of a function all come from it. <c>function.active</c> counts the calls
/// that have started and not yet ended.
/// </remarks>
public sealed class MetricsFunctionDecorator : FunctionDecorator
{
    /// <summary>The name of the meter of the metrics, for OpenTelemetry's <c>AddMeter</c>.</summary>
    public const string MeterName = "FunctionInjection";

    private static readonly Meter Meter = new(MeterName);

    // The boundaries OpenTelemetry suggests for the duration of a request, from 5 ms to 10 s.
    private static readonly Histogram<double> Duration = Meter.CreateHistogram(
        "function.duration",
        unit: "s",
        description: "The duration of the calls of a function.",
        advice: new InstrumentAdvice<double>
        {
            HistogramBucketBoundaries = [0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10],
        });

    private static readonly UpDownCounter<long> Active = Meter.CreateUpDownCounter<long>(
        "function.active",
        unit: "{call}",
        description: "The calls of a function in progress.");

    /// <inheritdoc/>
    public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(next);

        var started = Start(invocation);
        try
        {
            var result = next();
            Stop(invocation, started, null);
            return result;
        }
        catch (Exception exception)
        {
            Stop(invocation, started, exception);
            throw;
        }
    }

    /// <inheritdoc/>
    public override async Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
    {
        ArgumentNullException.ThrowIfNull(invocation);
        ArgumentNullException.ThrowIfNull(next);

        var started = Start(invocation);
        try
        {
            var result = await next().ConfigureAwait(false);
            Stop(invocation, started, null);
            return result;
        }
        catch (Exception exception)
        {
            Stop(invocation, started, exception);
            throw;
        }
    }

    private static long Start(FunctionInvocation invocation)
    {
        Active.Add(1, new KeyValuePair<string, object?>("function.name", invocation.Function.Name));
        return Stopwatch.GetTimestamp();
    }

    private static void Stop(FunctionInvocation invocation, long started, Exception? exception)
    {
        var seconds = Stopwatch.GetElapsedTime(started).TotalSeconds;
        var name = new KeyValuePair<string, object?>("function.name", invocation.Function.Name);

        Active.Add(-1, name);
        if (exception is null)
        {
            Duration.Record(seconds, name);
        }
        else
        {
            Duration.Record(seconds, name, new KeyValuePair<string, object?>("error.type", exception.GetType().FullName));
        }
    }
}
