[![Function Injection, library for .NET: every operation as a function, with a factory marked \[Function\].](https://raw.githubusercontent.com/KevinValmo/function-injection/main/site/og-image.png)](https://kevinvalmo.github.io/function-injection/)

# Function Injection

[![NuGet](https://img.shields.io/nuget/v/FunctionInjection.svg)](https://www.nuget.org/packages/FunctionInjection)
[![ci](https://github.com/KevinValmo/function-injection/actions/workflows/ci.yml/badge.svg)](https://github.com/KevinValmo/function-injection/actions/workflows/ci.yml)

Every operation in an application as a function: a delegate type, built by a factory that takes its dependencies and registered as a service. Code that needs the operation injects the delegate and calls it.

**Website:** [kevinvalmo.github.io/function-injection](https://kevinvalmo.github.io/function-injection/)

```csharp
public delegate Task<Order?> GetOrderById(Guid id, CancellationToken cancellationToken);

public static class OrderFunctions
{
    [Function]
    public static GetOrderById GetOrderById(IOrderRepository orders) => orders.GetAsync;
}

builder.Services.AddFunctions();

app.MapGet("/orders/{id}", (Guid id, GetOrderById getOrderById, CancellationToken cancellationToken) => getOrderById(id, cancellationToken));
```

- **Registration.** Mark a factory with `[Function]` and a source generator writes its registration, or register it by hand with `AddFunction`.
- **Catalog.** `IFunctionCatalog` lists every function with its name, description, tags, lifetime and dependencies.
- **Decorators.** Wrap one function with `Decorate`, or many at once with `AddFunctionDecorator`; tracing and metrics are built in.
- **Tools.** Expose functions from the catalog as tools to a `Microsoft.Extensions.AI` chat client or an MCP server.
- **Tests and startup.** `ReplaceFunction` swaps a function for a fake; `ValidateFunctions` creates every function once.
- **Speed.** A call is a plain delegate invocation: as fast as an interface, 19 to 27 times faster than a mediator ([benchmarks](https://github.com/KevinValmo/function-injection/blob/main/benchmarks/README.md)).
- **C# 15 ready.** A function can return a union: each outcome is its own type, and the compiler checks that the caller's `switch` covers every case ([example](https://github.com/KevinValmo/function-injection#results-as-unions-c-15)).

Everything lives in the `FunctionInjection` namespace, so one `using` brings in the attributes, the registration methods and the decorators; the tools are in `FunctionInjection.AI` and `FunctionInjection.Mcp`.

## Why functions

With interfaces, the unit the container knows about is the service: `IOrderService` is registered, and its methods exist only inside it. With functions, the unit is the operation. Each one is registered on its own, with a name, tags and its dependencies, so whatever works per operation needs no extra code: a consumer depends on exactly the operation it calls, a test replaces just that one with a lambda, a decorator goes in front of every operation tagged `write`, tracing and metrics report each operation by name, and a model can call the operations a filter selects as tools.

A one-method interface gets close to the first two, at the cost of an interface, a class and a registration for every operation, and still without a catalog. Here an operation is a delegate type and a static factory; the generator writes the registration and checks it at compile time.

## Install

```powershell
dotnet add package FunctionInjection
```

The package contains the library, for .NET 10 and .NET 11, and the source generator: `[Function]` works as soon as it is installed. `FunctionInjection.AI` and `FunctionInjection.Mcp` add tools for chat clients and MCP servers.

## Coming from MediatR

The same shape of code, without a dispatcher in the middle: the endpoint asks for the operation itself, and the compiler sees what it takes and what it returns.

| MediatR | Function Injection |
| --- | --- |
| `record GetOrder(Guid Id) : IRequest<Order?>` | `delegate Task<Order?> GetOrderById(Guid id, CancellationToken cancellationToken)` |
| `class GetOrderHandler : IRequestHandler<GetOrder, Order?>` | `[Function] static GetOrderById GetOrderById(IOrderRepository orders)` |
| `services.AddMediatR(c => c.RegisterServicesFromAssembly(...))` | `services.AddFunctions()`, written by the source generator |
| `await sender.Send(new GetOrder(id), cancellationToken)` | `await getOrderById(id, cancellationToken)` |
| `IPipelineBehavior<TRequest, TResponse>` | `FunctionDecorator`, with `AddFunctionDecorator` |
| A missing handler fails at run time | A factory that cannot be registered fails the build (FI001-FI009) |

- **What it does not do.** No notifications with multiple handlers, and no dispatch on a request type known only at run time: an operation has exactly one implementation, and the caller names its type. A stream is a function that returns an `IAsyncEnumerable<T>`.
- **Migrating step by step.** To turn a handler into a function, make its `Handle` method the lambda the factory returns, and its constructor parameters the factory's parameters. Both libraries can live in the same application while the migration is in progress.
- **Speed.** A call costs what a delegate invocation costs. In [the benchmarks](https://github.com/KevinValmo/function-injection/blob/main/benchmarks/README.md) a function takes 2.6 ns, like a service called through its interface, while MediatR takes 70 ns and Mediator 49 ns; with one behaviour in front, 22 ns against 103 and 74. Over a whole request, including the scope and service resolution, a function costs 1.2 times the interface, against 1.4 for MediatR and 1.7 for Mediator; with a behaviour, the function and MediatR are level (1.23 and 1.25) and Mediator is at 1.88.

## Registration with the source generator

The generator writes one registration for each factory marked with `[Function]`: the delegate type is the method's return type, and the dependencies are its parameters, however many there are. `AddFunctions` is generated as an internal method in the project's root namespace; it registers every marked factory in that project, only once no matter how many times it is called.

```csharp
[Function(Lifetime = ServiceLifetime.Singleton)]
public static GetToday GetToday(TimeProvider clock) => () => DateOnly.FromDateTime(clock.GetLocalNow().Date);

// A generic factory lists the type arguments to register it with, one attribute per registration.
[Function(typeof(Order))]
[Function(typeof(Invoice))]
public static Archive<T> Archive<T>(IStore store) where T : IDocument => ...
```

The package ships the generator alongside the library. A project that consumes the sources instead, for example through a git submodule (`git submodule add https://github.com/KevinValmo/function-injection`), references both projects:

```xml
<ProjectReference Include="..\function-injection\src\FunctionInjection\FunctionInjection.csproj" />
<ProjectReference Include="..\function-injection\src\FunctionInjection.Generators\FunctionInjection.Generators.csproj"
                  OutputItemType="Analyzer" ReferenceOutputAssembly="false" />
```

### From another project

In a solution with several projects, the functions often live in one project and the host in another, which cannot see an internal `AddFunctions`. In that case the functions project declares its registration method as a static partial method marked with `[FunctionRegistrations]`, with whatever name and accessibility it needs, and the generator writes its body instead of generating `AddFunctions`:

```csharp
// Shop.Ordering: the project with the functions.
public static partial class OrderingServices
{
    public static IServiceCollection AddOrdering(this IServiceCollection services) => services
        .AddScoped<IOrderRepository, OrderRepository>()
        .AddOrderingFunctions();

    [FunctionRegistrations]
    private static partial IServiceCollection AddOrderingFunctions(this IServiceCollection services);
}

// Shop.Api: the host.
builder.Services.AddOrdering();
```

- The method takes an `IServiceCollection` and either returns it or returns `void`, in a class that is neither generic nor nested; one per project.
- It can reach factories and delegates that are internal to its project: only the method itself needs to be visible to other projects.
- Each project's registrations run once, however many times the method is called: two projects that both depend on a third can both call its method.

### Diagnostics

Mistakes that manual registration only reveals at run time, the generator reports at compile time:

| Id | Error |
| --- | --- |
| FI001 | The factory is not static |
| FI002 | The factory does not return a delegate |
| FI003 | The factory, or a type containing it, is private or generic |
| FI004 | A parameter is passed by reference |
| FI005 | A generic factory has no type arguments, or the wrong number of them |
| FI006 | Two factories return the same delegate type |
| FI007 | Two functions have the same name |
| FI008 | A method marked with `[FunctionRegistrations]` is not a static partial method that takes an `IServiceCollection` |
| FI009 | Two methods in the same project are marked with `[FunctionRegistrations]` |

## Registration by hand

`AddFunction` takes the dependency types and the delegate type as type arguments, then the factory: a static method, an instance method or a lambda. Typed overloads cover zero to seven dependencies; a factory with more takes the `IServiceProvider` and resolves them itself. The two approaches can be mixed: a function that needs `Decorate` or the fluent settings is registered by hand, without `[Function]`.

```csharp
builder.Services.AddFunction<IOrderRepository, GetOrderById>(OrderFunctions.GetOrderById)
    .WithName("orders.get-by-id")
    .WithDescription("Gets an order by ID.")
    .WithTags("orders", "read");

builder.Services.AddFunction<TimeProvider, GetToday>(clock => () => DateOnly.FromDateTime(clock.GetLocalNow().Date))
    .WithLifetime(ServiceLifetime.Singleton);

builder.Services.AddFunction<PlaceOrder>(provider => OrderFunctions.PlaceOrder(
    provider.GetRequiredService<IOrderRepository>(),
    provider.GetRequiredService<ITransactionRunner>()));
```

## Metadata and catalog

`[FunctionMetadata]` on the delegate sets the name, description and tags; the fluent settings of a function registered by hand override them. Without a name, the function is named after its delegate type; a generic delegate includes its type arguments, as in `Func<Int32, String>`. Tags are trimmed and deduplicated case-insensitively, and an empty tag is rejected.

```csharp
[FunctionMetadata(Name = "orders.get-by-id", Description = "Gets an order by ID.", Tags = ["orders", "read"])]
public delegate Task<Order?> GetOrderById(Guid id, CancellationToken cancellationToken);

foreach (var function in app.Services.GetRequiredService<IFunctionCatalog>().Functions)
{
    Console.WriteLine($"{function.Name} ({function.Lifetime}) <- {string.Join(", ", function.Dependencies.Select(type => type.Name))}");
}
```

`Dependencies` lists the types the factory asks for; for a factory that takes the `IServiceProvider`, that is the only one it reports.

## Rules

- Functions are scoped unless another lifetime is specified: `Lifetime` on `[Function]`, or `WithLifetime` by hand.
- Each delegate type can be registered only once, and function names must be unique. Since names can change until the catalog is built, for functions registered by hand the check runs when `IFunctionCatalog` is first resolved.
- A registration is frozen once its function has been resolved or the catalog has been built: calling `WithName`, `WithDescription`, `WithTags`, `WithLifetime` or `Decorate` after that throws.
- Missing dependencies fail when the function is first resolved, with the container's error as the inner exception (a factory that takes the `IServiceProvider` throws whatever its own code throws). Nothing is checked at startup unless `ValidateFunctions` is called, and the DI container remains responsible for validating the transitive dependency graph.
- A scoped function must not be kept beyond its scope, and capturing a scoped service does not make that service thread-safe.
- A singleton function must depend only on singletons: the container's scope validation, when enabled (it is by default in Development), reports a scoped dependency.

## Composition

A factory depends on another function by declaring its delegate type as a parameter, which keeps what an operation needs explicit:

```csharp
[Function]
public static GetOrderSummary GetOrderSummary(GetOrderById getOrderById) => async (id, cancellationToken) =>
{
    var order = await getOrderById(id, cancellationToken);
    return order is null ? null : new OrderSummary(order.Id, order.Total);
};
```

The same approach works when only some callers need a behaviour, such as a transaction around one operation: write a function with its own type that calls the other one, rather than a decorator that every caller gets.

## Results as unions (C# 15)

A function that can end in more than one way can return a C# 15 union, available with .NET 11: each outcome is its own type, the function returns one of them, and the caller's `switch` needs no default case, because the compiler knows every case.

```csharp
public sealed record NotFound(Guid Id);
public readonly union OrderResult(Order, NotFound);

public delegate Task<OrderResult> GetOrderById(Guid id, CancellationToken cancellationToken);

[Function]
public static GetOrderById GetOrderById(IOrderRepository orders) => async (id, cancellationToken) =>
    await orders.FindAsync(id, cancellationToken) is { } order ? order : new NotFound(id);

app.MapGet("/orders/{id}", async (Guid id, GetOrderById getOrderById, CancellationToken ct) =>
    await getOrderById(id, ct) switch
    {
        Order order => Results.Ok(order),
        NotFound => Results.NotFound(),
    });
```

To the library a union is just another result type: the generator registers the function, and decorators see the union as `TResult`, as the tests verify on .NET 11.

## Decorators

`Decorate` wraps one function without changing its type, so every caller gets the wrapped version:

```csharp
builder.Services.AddFunction<IOrderRepository, GetOrderById>(OrderFunctions.GetOrderById)
    .Decorate((inner, provider) =>
    {
        var logger = provider.GetRequiredService<ILogger<GetOrderById>>();
        return async (id, cancellationToken) =>
        {
            logger.LogDebug("Looking up order {OrderId}", id);
            return await inner(id, cancellationToken);
        };
    });
```

A decorator that needs no services takes only the inner function. Decorators wrap in the order they are added, so the last one added runs first; they are applied when the function is created and receive the same `IServiceProvider` as the factory.

### Many functions at once

`AddFunctionDecorator` puts one decorator in front of every function, marked with `[Function]` or registered by hand, whatever its signature, or in front of those a filter accepts:

```csharp
public sealed class Timing(ILogger<Timing> logger) : FunctionDecorator
{
    public override async Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return await next();
        }
        finally
        {
            logger.LogInformation("{Function} took {Elapsed}", invocation.Function.Name, Stopwatch.GetElapsedTime(started));
        }
    }
}

builder.Services.AddFunctionDecorator<Timing>();
builder.Services.AddFunctionDecorator<InTransaction>(function => function.Tags.Contains("write"));
```

- A function that returns a `Task`, `Task<T>`, `ValueTask` or `ValueTask<T>` goes through `InvokeAsync`; any other goes through `Invoke`. A function with no return value has `NoResult` as its result.
- `FunctionInvocation` exposes the function's catalog entry (`Function`), the services it was created from (`Services`) and the call's arguments (`Arguments`, boxed only when read).
- The decorator is a service, created along with the function from the same services: transient unless registered otherwise. The last one added runs first, and all of them run before those added with `Decorate`.
- A function with no decorators is exactly the delegate its factory returned, with nothing in between.
- The source generator writes the wrapper that makes this work without reflection: for each `[Function]`, and for each delegate type a project registers with `AddFunction`. A function is left as it is when there is no wrapper for it:
  - its signature is one a lambda cannot have: `ref`, `in` or `out` parameters, pointers, ref structs such as `Span<T>`;
  - it is registered by hand where the generator cannot name its delegate type: a private delegate, or a type parameter, as in a generic method that calls `AddFunction<T>`.

### Tracing and metrics

The library comes with two decorators, which take the same filter as any other. OpenTelemetry collects their output from the activity source and the meter named `FunctionInjection`:

```csharp
builder.Services.AddFunctionTracing();
builder.Services.AddFunctionMetrics();
builder.Services.AddOpenTelemetry()
    .WithTracing(tracing => tracing.AddSource(TracingFunctionDecorator.ActivitySourceName))
    .WithMetrics(metrics => metrics.AddMeter(MetricsFunctionDecorator.MeterName));
```

- `AddFunctionTracing`: one span per call, named after the function, with `function.name` and `function.tags`, marked as an error when the call throws.
- `AddFunctionMetrics`: `function.duration`, a histogram in seconds tagged with `function.name` and, when the call throws, the exception type in `error.type`, from which call counts, percentiles and error rates per function are derived; and `function.active`, the number of calls in progress.

They also cover the functions registered by hand. One that only the worker needs, for example, is registered in the worker instead of being marked with `[Function]`, which would register it in every application that calls `AddFunctions`:

```csharp
public delegate Task<int> PurgeExpiredOrders(CancellationToken cancellationToken);

builder.Services.AddFunction<IOrderRepository, TimeProvider, PurgeExpiredOrders>(OrderCleaning.PurgeExpiredOrders)
    .WithName("orders.purge-expired")
    .WithTags("write");

builder.Services.AddFunctionTracing(function => function.Tags.Contains("write"));
builder.Services.AddFunctionMetrics(function => function.Tags.Contains("write"));
```

Each call leaves a span named `orders.purge-expired` and its duration in `function.duration`: the filter reads the name and the tags given by hand, as it does those of `[FunctionMetadata]`.

## Tools for AI and MCP

The catalog already knows what a model needs to call a function: a name, a description and the parameters. Two extra packages turn the functions a filter accepts into tools, with no wrapper to write for each one.

```csharp
[FunctionMetadata(Name = "orders.find", Description = "Finds an order by its number.", Tags = ["tool"])]
public delegate Task<Order?> FindOrder([Description("The number of the order.")] int number, CancellationToken cancellationToken);

// FunctionInjection.AI: tools for a Microsoft.Extensions.AI chat client.
var tools = app.Services.GetFunctionTools(function => function.Tags.Contains("tool"));
var response = await chatClient.GetResponseAsync(messages, new ChatOptions { Tools = [.. tools] });

// FunctionInjection.Mcp: tools served by an MCP server, alongside any others it has.
builder.Services.AddMcpServer()
    .WithHttpTransport()
    .WithFunctionTools(
        function => function.Tags.Contains("tool"),
        (function, options) => options.ReadOnly = function.Tags.Contains("read"));
```

- The tool's name is the function's name, limited to the characters models accept (`orders.find` becomes `orders_find`); `[Description]` on a delegate parameter describes it to the model; the cancellation token is not a tool parameter.
- The filter has no default: a tool is something a model can do, and each one should be a deliberate choice. The second argument adjusts each tool's options before it is created: its name, the MCP hints, how the result is returned.
- A tool resolves its function when it is called: from the MCP request's scope, from the services the chat client passes to the call (`FunctionInvokingChatClient` does), or otherwise from the services the tools were created from. A scoped function needs one of these to be a scope.
- A function that takes a single request record gets a single parameter holding it: models handle a few flat parameters better, so such a tool is still best written by hand on top of the function.

## Tests and startup

`ReplaceFunction` replaces a registered function with the given delegate, decorators included, and the function keeps its catalog entry. It throws when no function of that type is registered.

```csharp
factory.WithWebHostBuilder(host => host.ConfigureTestServices(services =>
    services.ReplaceFunction<GetOrderById>((id, cancellationToken) => Task.FromResult<Order?>(fakeOrder))));
```

`ValidateFunctions` creates every registered function once, in a dedicated scope, and throws an `AggregateException` listing every function that cannot be created. It runs the factories and the decorators, so singleton functions are created for good; scoped and transient ones are discarded with the scope.

```csharp
app.Services.ValidateFunctions();
```

## Native AOT

Factories are invoked and services resolved through generic calls: the library does not inspect factory parameters or compile expression trees at run time, and `IsAotCompatible` turns on the trimming and AOT analyzers for it. The two tools packages read the delegate through reflection, as the libraries they build on do, so they do not support Native AOT.

## Contributing

How to build and test the library, how the repository is organized and how a version is released: [CONTRIBUTING.md](https://github.com/KevinValmo/function-injection/blob/main/CONTRIBUTING.md).

## Author

Function Injection is written by [Kevin Valmorbida](https://kevinvalmo.github.io/).

Also by the author: [dbmcp](https://kevinvalmo.github.io/dbmcp/), an MCP server that gives AI agents read-only access to SQL Server, PostgreSQL, SQLite and Oracle.
