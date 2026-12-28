using System.Diagnostics.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

/// <summary>The metrics AddFunctionMetrics gives: the duration of the calls, and the calls in progress.</summary>
public sealed class FunctionMetricsTests : IDisposable
{
    private sealed record Measurement(string Instrument, double Value, IReadOnlyDictionary<string, object?> Tags);

    private readonly List<Measurement> measurements = [];
    private readonly MeterListener listener = new();

    public FunctionMetricsTests()
    {
        listener.InstrumentPublished = (instrument, meterListener) =>
        {
            if (instrument.Meter.Name == MetricsFunctionDecorator.MeterName)
            {
                meterListener.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Add(instrument, value, tags));
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Add(instrument, value, tags));
        listener.Start();
    }

    public void Dispose() => listener.Dispose();

    private void Add(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags)
    {
        var measurement = new Measurement(instrument.Name, value, tags.ToArray().ToDictionary(tag => tag.Key, tag => tag.Value));
        lock (measurements)
        {
            measurements.Add(measurement);
        }
    }

    private List<Measurement> Of(string function)
    {
        lock (measurements)
        {
            return [.. measurements.Where(measurement => Equals(measurement.Tags["function.name"], function))];
        }
    }

    private static ServiceProvider BuildProvider() =>
        new ServiceCollection().AddSampleServices().AddFunctions().AddFunctionMetrics().BuildServiceProvider(validateScopes: true);

    [Fact]
    public async Task A_call_is_counted_while_it_runs_and_its_duration_is_recorded_when_it_ends()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<AddAsync>()(1, 2));

        Assert.Collection(
            Of("AddAsync"),
            started => Assert.Equal(("function.active", 1d), (started.Instrument, started.Value)),
            ended => Assert.Equal(("function.active", -1d), (ended.Instrument, ended.Value)),
            duration =>
            {
                Assert.Equal("function.duration", duration.Instrument);
                Assert.True(duration.Value > 0);
                Assert.False(duration.Tags.ContainsKey("error.type"));
            });
    }

    [Fact]
    public void A_function_that_is_not_async_is_measured_too()
    {
        using var provider = BuildProvider();

        provider.GetRequiredService<Describe>()(5);

        Assert.Equal(["function.active", "function.active", "function.duration"], Of("Describe").Select(measurement => measurement.Instrument));
    }

    [Fact]
    public void A_function_registered_by_hand_is_measured_too()
    {
        var services = new ServiceCollection().AddFunctionMetrics();
        services.AddFunction<Func<string, string>>(() => text => text).WithName("by-hand.measured");
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<Func<string, string>>()("text");

        Assert.Equal(
            ["function.active", "function.active", "function.duration"],
            Of("by-hand.measured").Select(measurement => measurement.Instrument));
    }

    [Fact]
    public async Task A_call_that_throws_is_recorded_with_the_type_of_the_exception_and_is_no_longer_in_progress()
    {
        await using var provider = BuildProvider();
        await using var scope = provider.CreateAsyncScope();

        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Fail>()());

        var recorded = Of("Fail");
        Assert.Equal(0, recorded.Where(measurement => measurement.Instrument == "function.active").Sum(measurement => measurement.Value));
        var duration = Assert.Single(recorded, measurement => measurement.Instrument == "function.duration");
        Assert.Equal("System.InvalidOperationException", duration.Tags["error.type"]);
    }

    [Fact]
    public void A_filter_chooses_the_functions_to_measure()
    {
        using var provider = new ServiceCollection().AddSampleServices().AddFunctions()
            .AddFunctionMetrics(function => function.Tags.Contains("audited"))
            .BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<Audited>()(4);
        scope.ServiceProvider.GetRequiredService<GetNow>()();

        Assert.NotEmpty(Of("Audited"));
        Assert.Empty(Of("GetNow"));
    }
}
