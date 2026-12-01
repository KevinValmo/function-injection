using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

/// <summary>The decorators added with AddFunctionDecorator, in front of the generated functions.</summary>
public sealed class FunctionDecoratorTests
{
    private sealed class Recorder
    {
        public List<string> Lines { get; } = [];
    }

    private sealed class Recording(Recorder recorder) : FunctionDecorator
    {
        public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
        {
            recorder.Lines.Add($"{invocation.Function.Name}({string.Join(", ", invocation.Arguments)})");
            var result = next();
            recorder.Lines.Add($"{invocation.Function.Name} = {result}");
            return result;
        }

        public override async Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
        {
            recorder.Lines.Add($"async {invocation.Function.Name}({string.Join(", ", invocation.Arguments)})");
            var result = await next();
            recorder.Lines.Add($"async {invocation.Function.Name} = {result}");
            return result;
        }
    }

    private sealed class Outer(Recorder recorder) : FunctionDecorator
    {
        public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
        {
            recorder.Lines.Add("outer in");
            var result = next();
            recorder.Lines.Add("outer out");
            return result;
        }
    }

    private sealed class Scoped(IServiceProvider services, Recorder recorder) : FunctionDecorator
    {
        public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
        {
            recorder.Lines.Add(ReferenceEquals(services, invocation.Services) ? "same services" : "other services");
            return next();
        }
    }

    private static (ServiceProvider Provider, Recorder Recorder) Build(Action<IServiceCollection> decorate)
    {
        var recorder = new Recorder();
        var services = new ServiceCollection().AddSampleServices().AddSingleton(recorder).AddFunctions();
        decorate(services);
        return (services.BuildServiceProvider(validateScopes: true), recorder);
    }

    [Fact]
    public void A_decorator_sees_the_name_the_arguments_and_the_result_of_a_call()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Recording>());
        using var _ = provider;

        Assert.Equal("#5", provider.GetRequiredService<Describe>()(5));

        Assert.Equal(["Describe(5)", "Describe = #5"], recorder.Lines);
    }

    [Fact]
    public async Task A_function_that_returns_a_task_goes_through_the_async_method()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Recording>());
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal(3, await scope.ServiceProvider.GetRequiredService<AddAsync>()(1, 2));

        Assert.Equal(["async AddAsync(1, 2)", "async AddAsync = 3"], recorder.Lines);
    }

    [Fact]
    public async Task Every_kind_of_result_is_decorated_and_the_function_still_does_its_work()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Recording>());
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();
        var functions = scope.ServiceProvider;

        await functions.GetRequiredService<Touch>()("this");
        functions.GetRequiredService<Reset>()();
        Assert.Equal("hello", await functions.GetRequiredService<Echo>()("hello"));
        await functions.GetRequiredService<Flush>()();

        Assert.Equal(["touch this", "reset", "flush"], provider.GetRequiredService<Journal>().Entries);
        Assert.Equal(
            [
                "async Touch(this)", "async Touch = NoResult { }",
                "Reset()", "Reset = NoResult { }",
                "async Echo(hello)", "async Echo = hello",
                "async Flush()", "async Flush = NoResult { }",
            ],
            recorder.Lines);
    }

    [Fact]
    public void A_filter_chooses_the_functions_by_their_metadata()
    {
        var (provider, recorder) = Build(services =>
            services.AddFunctionDecorator<Recording>(function => function.Tags.Contains("audited")));
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Equal(8, scope.ServiceProvider.GetRequiredService<Audited>()(4));
        Assert.Equal("#4", scope.ServiceProvider.GetRequiredService<Describe>()(4));

        Assert.Equal(["Audited(4)", "Audited = 8"], recorder.Lines);
    }

    [Fact]
    public void The_last_decorator_added_runs_first()
    {
        var (provider, recorder) = Build(services => services
            .AddFunctionDecorator<Recording>()
            .AddFunctionDecorator<Outer>());
        using var _ = provider;

        provider.GetRequiredService<Describe>()(1);

        Assert.Equal(["outer in", "Describe(1)", "Describe = #1", "outer out"], recorder.Lines);
    }

    [Fact]
    public async Task Three_decorators_of_an_async_function_run_in_order_around_it()
    {
        var (provider, recorder) = Build(services => services
            .AddFunctionDecorator<Recording>()
            .AddFunctionDecorator<AsyncOuter>()
            .AddFunctionDecorator<AsyncOuter>());
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Equal(5, await scope.ServiceProvider.GetRequiredService<AddAsync>()(2, 3));

        Assert.Equal(["async outer in", "async outer in", "async AddAsync(2, 3)", "async AddAsync = 5", "async outer out", "async outer out"], recorder.Lines);
    }

    private sealed class AsyncOuter(Recorder recorder) : FunctionDecorator
    {
        public override async Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
        {
            recorder.Lines.Add("async outer in");
            var result = await next();
            recorder.Lines.Add("async outer out");
            return result;
        }
    }

    [Fact]
    public void A_decorator_is_created_from_the_services_of_its_function()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Scoped>());
        using var _ = provider;
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<GetNow>()();

        Assert.Equal(["same services"], recorder.Lines);
    }

    [Fact]
    public async Task An_exception_of_the_function_reaches_the_caller()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Recording>());
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Fail>()());

        Assert.Equal("It fails.", exception.Message);
        Assert.Equal(["async Fail()"], recorder.Lines);
    }

    [Fact]
    public void A_function_with_a_ref_struct_in_its_signature_is_left_as_it_is()
    {
        var (provider, recorder) = Build(services => services.AddFunctionDecorator<Recording>());
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Equal(3, scope.ServiceProvider.GetRequiredService<Length>()("abc"));

        Assert.Empty(recorder.Lines);
    }

    [Fact]
    public void A_function_written_by_hand_is_not_decorated()
    {
        var (provider, recorder) = Build(services =>
        {
            services.AddFunctionDecorator<Recording>();
            services.AddFunction<Func<int>>(() => () => 1);
        });
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Equal(1, scope.ServiceProvider.GetRequiredService<Func<int>>()());

        Assert.Empty(recorder.Lines);
    }

    [Fact]
    public async Task Tracing_gives_a_span_for_each_call_and_marks_the_ones_that_fail()
    {
        var spans = new List<Activity>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == TracingFunctionDecorator.ActivitySourceName,
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity =>
            {
                lock (spans)
                {
                    spans.Add(activity);
                }
            },
        };
        ActivitySource.AddActivityListener(listener);

        // Other tests run at the same time: only the spans under this one are counted.
        using var root = new Activity("test").Start();
        var (provider, _) = Build(services => services.AddFunctionTracing());
        await using var disposal = provider;
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal("#42", scope.ServiceProvider.GetRequiredService<Total>()());
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Fail>()());

        Activity[] mine;
        lock (spans)
        {
            mine = [.. spans.Where(span => span.TraceId == root.TraceId)];
        }

        var total = Assert.Single(mine, span => span.DisplayName == "numbers.total");
        Assert.Equal("numbers", total.GetTagItem("function.tags"));
        Assert.Equal(ActivityStatusCode.Unset, total.Status);
        // The functions it calls are spans of their own, inside it.
        Assert.Equal(total.SpanId, Assert.Single(mine, span => span.DisplayName == "GetNow").ParentSpanId);
        Assert.Equal(total.SpanId, Assert.Single(mine, span => span.DisplayName == "Describe").ParentSpanId);

        var failed = Assert.Single(mine, span => span.DisplayName == "Fail");
        Assert.Equal(ActivityStatusCode.Error, failed.Status);
        Assert.Equal("It fails.", failed.StatusDescription);
    }
}
