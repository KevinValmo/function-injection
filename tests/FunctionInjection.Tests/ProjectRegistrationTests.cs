using Greetings;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

/// <summary>
/// The functions of another project, FunctionInjection.Tests.Library, registered by the method it declared
/// with [FunctionRegistrations], next to the ones of this project.
/// </summary>
public sealed class ProjectRegistrationTests
{
    private static IReadOnlyList<string> Names(IServiceProvider provider) =>
        [.. provider.GetRequiredService<IFunctionCatalog>().Functions.Select(function => function.Name)];

    [Fact]
    public void A_project_registers_its_functions_for_another_one()
    {
        using var provider = new ServiceCollection().AddGreetings().BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        Assert.Equal("Hello, Ada", scope.ServiceProvider.GetRequiredService<Greet>()("Ada"));
        Assert.Equal(["CountGreetings", "Greet"], Names(provider));
    }

    [Fact]
    public void Two_projects_that_need_a_third_one_register_it_once()
    {
        using var provider = new ServiceCollection().AddGreetings().AddGreetings().BuildServiceProvider(validateScopes: true);

        Assert.Equal(["CountGreetings", "Greet"], Names(provider));
    }

    [Fact]
    public void The_registration_of_this_project_can_be_called_twice()
    {
        using var provider = new ServiceCollection().AddSampleServices().AddFunctions().AddFunctions().BuildServiceProvider();

        Assert.Equal(Names(provider).Distinct(), Names(provider));
        Assert.Contains("GetNow", Names(provider));
    }

    [Fact]
    public void The_functions_of_both_projects_share_the_catalog_and_the_decorators()
    {
        var services = new ServiceCollection().AddSampleServices().AddFunctions().AddGreetings();
        services.AddSingleton<CallLog>().AddFunctionDecorator<LoggingDecorator>();
        using var provider = services.BuildServiceProvider(validateScopes: true);
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetRequiredService<Greet>()("Ada");
        scope.ServiceProvider.GetRequiredService<GetNow>()();

        Assert.Contains("Greet", Names(provider));
        Assert.Contains("GetNow", Names(provider));
        Assert.Equal(["Greet", "GetNow"], provider.GetRequiredService<CallLog>().Calls);
    }

    private sealed class CallLog
    {
        public List<string> Calls { get; } = [];
    }

    private sealed class LoggingDecorator(CallLog log) : FunctionDecorator
    {
        public override TResult Invoke<TResult>(FunctionInvocation invocation, Func<TResult> next)
        {
            log.Calls.Add(invocation.Function.Name);
            return next();
        }
    }
}
