#if NET11_0_OR_GREATER
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

// The unions of C# 15, which comes with .NET 11, as the results of functions: the source generator registers
// the function, a decorator sees the union, the caller switches on its cases with nothing left over.

public sealed record Invoice(int Number, string Customer);

public sealed record NoInvoice(int Number);

public readonly union FindInvoiceResult(Invoice, NoInvoice);

public delegate Task<FindInvoiceResult> FindInvoice(int number, CancellationToken cancellationToken);

public static class InvoiceFunctions
{
    [Function]
    public static FindInvoice FindInvoice() => async (number, cancellationToken) =>
    {
        await Task.Yield();
        return number == 7 ? new Invoice(7, "Bepi") : new NoInvoice(number);
    };
}

public sealed class UnionTests
{
    // No default case: the compiler knows the cases of the union.
    private static string Describe(FindInvoiceResult result) => result switch
    {
        Invoice invoice => $"invoice {invoice.Number} for {invoice.Customer}",
        NoInvoice none => $"no invoice {none.Number}",
    };

    [Fact]
    public async Task A_function_returns_a_union_and_the_caller_switches_on_its_cases()
    {
        using var provider = new ServiceCollection().AddSampleServices().AddFunctions().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();
        var findInvoice = scope.ServiceProvider.GetRequiredService<FindInvoice>();

        Assert.Equal("invoice 7 for Bepi", Describe(await findInvoice(7, TestContext.Current.CancellationToken)));
        Assert.Equal("no invoice 8", Describe(await findInvoice(8, TestContext.Current.CancellationToken)));
    }

    [Fact]
    public async Task A_decorator_sees_the_union_as_the_result_of_the_call()
    {
        var services = new ServiceCollection().AddSampleServices().AddFunctions();
        services.AddSingleton<ResultTypes>().AddFunctionDecorator<RecordingResultType>(function => function.DelegateType == typeof(FindInvoice));
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        var result = await scope.ServiceProvider.GetRequiredService<FindInvoice>()(7, TestContext.Current.CancellationToken);

        Assert.Equal("invoice 7 for Bepi", Describe(result));
        Assert.Equal([typeof(FindInvoiceResult)], provider.GetRequiredService<ResultTypes>().Types);
    }

    private sealed class ResultTypes
    {
        public List<Type> Types { get; } = [];
    }

    private sealed class RecordingResultType(ResultTypes types) : FunctionDecorator
    {
        public override Task<TResult> InvokeAsync<TResult>(FunctionInvocation invocation, Func<Task<TResult>> next)
        {
            types.Types.Add(typeof(TResult));
            return next();
        }
    }
}
#endif
