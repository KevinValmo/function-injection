# Benchmarks

The same operation four ways, measured with [BenchmarkDotNet](https://benchmarkdotnet.org): get an order by its id from a scoped repository, as a handler that uses a `DbContext` does. The repository returns a completed task it keeps, so what is measured is the way the call reaches the operation, not the work of the operation.

| Way | What it is |
| --- | --- |
| Interface | `IOrderService`, a scoped service called through its interface: the baseline |
| Function | `GetOrder`, a delegate made by a factory marked with `[Function]` |
| MediatR | `ISender.Send(new GetOrderRequest(42))`, with MediatR 12.5.0, the last version under Apache 2.0 |
| Mediator | `ISender.Send(new GetOrderMessage(42))`, with [Mediator](https://github.com/martinothamar/Mediator) 3.0.2 and its source generator, scoped because its handler uses a scoped repository |

With **Behaviors**, each way has one behaviour in front of it that counts the calls: a decorator class written by hand for the interface, a `FunctionDecorator` added with `AddFunctionDecorator` for the function, an open `IPipelineBehavior<,>` for MediatR and for Mediator. Before measuring, every way is called once and checked: the right order comes back, and the behaviour ran.

## One call

What is called is already resolved in the scope: what an operation costs each time it is used.

| Way | Behaviors | Mean | Ratio | Allocated |
| --- | --- | ---: | ---: | ---: |
| Interface | no | 2.5 ns | 1.00 | - |
| Function | no | 2.6 ns | 1.03 | - |
| MediatR | no | 69.6 ns | 27.72 | 144 B |
| Mediator | no | 49.0 ns | 19.51 | 80 B |
| Interface | yes | 2.8 ns | 1.00 | - |
| Function | yes | 21.8 ns | 7.72 | 200 B |
| MediatR | yes | 103.3 ns | 36.64 | 376 B |
| Mediator | yes | 74.2 ns | 26.33 | 168 B |

## One request

A scope, what the endpoint asks for resolved in it, one call, the scope disposed: what a web request pays, from the container to the result.

| Way | Behaviors | Mean | Ratio | Allocated |
| --- | --- | ---: | ---: | ---: |
| Interface | no | 91.0 ns | 1.00 | 360 B |
| Function | no | 110.3 ns | 1.21 | 416 B |
| MediatR | no | 130.7 ns | 1.44 | 512 B |
| Mediator | no | 154.8 ns | 1.70 | 480 B |
| Interface | yes | 131.9 ns | 1.00 | 392 B |
| Function | yes | 161.6 ns | 1.23 | 800 B |
| MediatR | yes | 165.0 ns | 1.25 | 744 B |
| Mediator | yes | 247.9 ns | 1.88 | 984 B |

## Reading them

- **A call is a call of a delegate.** Without behaviours a function costs what the interface costs, with nothing allocated. A mediator pays its dispatch on every call: the request object, the lookup of its handler, the handler itself.
- **A behaviour for many functions** goes through the wrapper the source generator writes: no reflection and no boxing of the arguments, which are boxed only if the decorator reads them, but the call itself is allocated (what the decorator sees, and the step to the function). It is the fastest of the three ways to put a behaviour in front of every operation, and it allocates a little more than Mediator. `Decorate`, on a single function, wraps it in a delegate of the same type, with no pipeline in between.
- **In a whole request the container weighs more than the call.** A function costs about 20 ns and 56 B more than an interface: it is a closure made in the scope, an object and a delegate, where the service is one object. Both mediators cost more; Mediator, built to be a singleton, pays for being scoped.
- **Nanoseconds.** Next to a query to a database these are small numbers: what they show is that writing every operation as a function costs nothing at the call and little in the request.

## Where and how

```
BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26340.10032)
AMD Ryzen 7 7800X3D 4.19GHz, 1 CPU, 16 logical and 8 physical cores
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4
```

Measured on 27 November 2026. The full reports, with error and deviation, are in [results](results); BenchmarkDotNet is a preview because the last stable version does not recognise .NET 11 yet. To run them again, from the root of the repository:

```powershell
dotnet run -c Release --project benchmarks/FunctionInjection.Benchmarks -- --filter *
```
