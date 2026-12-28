using System.Diagnostics;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

/// <summary>The decorators added with AddFunctionDecorator, in front of the functions: generated, or registered by hand.</summary>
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
    public async Task A_function_registered_by_hand_is_decorated_however_its_factory_gets_its_dependencies()
    {
        var (provider, recorder) = Build(services =>
        {
            services.AddFunctionDecorator<Recording>();
            services.AddFunction<Func<int>>(() => () => 1);
            services.AddFunction<Clock, ByHand>(clock => async value =>
            {
                await Task.Yield();
                return clock.Now + value;
            });
            services.AddFunction<Func<string, int>>(provider => text => text.Length + provider.GetRequiredService<Clock>().Now);
        });
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal(1, scope.ServiceProvider.GetRequiredService<Func<int>>()());
        Assert.Equal(50, await scope.ServiceProvider.GetRequiredService<ByHand>()(8));
        Assert.Equal(45, scope.ServiceProvider.GetRequiredService<Func<string, int>>()("abc"));

        Assert.Equal(
            [
                "Func<Int32>()", "Func<Int32> = 1",
                "async by-hand(8)", "async by-hand = 50",
                "Func<String, Int32>(abc)", "Func<String, Int32> = 45",
            ],
            recorder.Lines);
    }

    [Fact]
    public async Task A_filter_sees_the_settings_given_by_hand()
    {
        var (provider, recorder) = Build(services =>
        {
            services.AddFunctionDecorator<Recording>(function => function.Tags.Contains("worker"));
            services.AddFunction<ByHand>(() => value => Task.FromResult(value))
                .WithName("jobs.run")
                .WithTags("worker")
                .WithLifetime(ServiceLifetime.Singleton);
            services.AddFunction<Func<int>>(() => () => 1);
        });
        await using var _ = provider;
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal(1, scope.ServiceProvider.GetRequiredService<Func<int>>()());
        Assert.Equal(2, await provider.GetRequiredService<ByHand>()(2));

        Assert.Equal(["async jobs.run(2)", "async jobs.run = 2"], recorder.Lines);
    }

    [Fact]
    public void The_decorators_of_many_functions_run_before_the_ones_of_a_single_function()
    {
        var (provider, recorder) = Build(services =>
        {
            services.AddFunctionDecorator<Recording>();
            services.AddFunction<Func<int>>(() => () => 1).Decorate((inner, functions) => () =>
            {
                functions.GetRequiredService<Recorder>().Lines.Add("own");
                return inner() + 1;
            });
        });
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Equal(2, scope.ServiceProvider.GetRequiredService<Func<int>>()());

        Assert.Equal(["Func<Int32>()", "own", "Func<Int32> = 2"], recorder.Lines);
    }

    [Fact]
    public void A_function_registered_by_hand_is_left_as_it_is_when_the_generator_cannot_name_its_type()
    {
        Private one = () => 1;
        Generic<string> two = () => "two";
        var (provider, recorder) = Build(services =>
        {
            services.AddFunctionDecorator<Recording>();
            services.AddFunction<Private>(() => one);
            AddGeneric(services, two);
        });
        using var _ = provider;
        using var scope = provider.CreateScope();

        Assert.Same(one, scope.ServiceProvider.GetRequiredService<Private>());
        Assert.Same(two, scope.ServiceProvider.GetRequiredService<Generic<string>>());

        Assert.Empty(recorder.Lines);
    }

    [FunctionMetadata(Name = "by-hand")]
    internal delegate Task<int> ByHand(int value);

    internal delegate T Generic<T>();

    private delegate int Private();

    private static void AddGeneric<T>(IServiceCollection services, Generic<T> function) =>
        services.AddFunction<Generic<T>>(() => function);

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
        var (provider, _) = Build(services =>
        {
            services.AddFunctionTracing();
            services.AddFunction<GetNow, ByHand>(getNow => value => Task.FromResult(getNow() + value)).WithTags("worker");
        });
        await using var disposal = provider;
        await using var scope = provider.CreateAsyncScope();

        Assert.Equal("#42", scope.ServiceProvider.GetRequiredService<Total>()());
        await Assert.ThrowsAsync<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<Fail>()());
        Assert.Equal(50, await scope.ServiceProvider.GetRequiredService<ByHand>()(8));

        Activity[] mine;
        lock (spans)
        {
            mine = [.. spans.Where(span => span.TraceId == root.TraceId)];
        }

        var total = Assert.Single(mine, span => span.DisplayName == "numbers.total");
        Assert.Equal("numbers", total.GetTagItem("function.tags"));
        Assert.Equal(ActivityStatusCode.Unset, total.Status);
        // The functions it calls are spans of their own, inside it.
        Assert.Single(mine, span => span.DisplayName == "GetNow" && span.ParentSpanId == total.SpanId);
        Assert.Equal(total.SpanId, Assert.Single(mine, span => span.DisplayName == "Describe").ParentSpanId);

        // A function registered by hand is traced like a generated one.
        var byHand = Assert.Single(mine, span => span.DisplayName == "by-hand");
        Assert.Equal("worker", byHand.GetTagItem("function.tags"));
        Assert.Single(mine, span => span.DisplayName == "GetNow" && span.ParentSpanId == byHand.SpanId);

        var failed = Assert.Single(mine, span => span.DisplayName == "Fail");
        Assert.Equal(ActivityStatusCode.Error, failed.Status);
        Assert.Equal("It fails.", failed.StatusDescription);
    }
}
