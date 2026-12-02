using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

/// <summary>The AddFunctions the generator wrote for this assembly, from SampleFunctions.</summary>
public sealed class GeneratedRegistrationTests
{
    private static ServiceProvider BuildProvider() =>
        new ServiceCollection().AddSampleServices().AddFunctions().BuildServiceProvider(validateScopes: true);

    private static FunctionMetadata Entry<TFunction>(IServiceProvider provider) =>
        provider.GetRequiredService<IFunctionCatalog>().Functions.Single(function => function.DelegateType == typeof(TFunction));

    [Fact]
    public void Every_marked_factory_is_in_the_catalog()
    {
        using var provider = BuildProvider();

        var names = provider.GetRequiredService<IFunctionCatalog>().Functions.Select(function => function.Name);

        Assert.Equal(
            [
                "AddAsync", "Audited", "Default<Int32>", "Default<String>", "Describe", "Echo", "Fail",
#if NET11_0_OR_GREATER
                // The function that returns a C# 15 union: UnionTests.
                "FindInvoice",
#endif
                "Flush", "GetNow", "Length", "NeedsMissing", "Reset", "SumOfEight", "Touch", "numbers.total", "orders.find",
            ],
            names);
    }

    [Fact]
    public void A_function_is_created_with_its_dependencies()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.Equal("#42", scope.ServiceProvider.GetRequiredService<Total>()());
    }

    [Fact]
    public void The_catalog_reports_the_parameters_of_the_factory_as_dependencies()
    {
        using var provider = BuildProvider();

        Assert.Equal([typeof(GetNow), typeof(Describe)], Entry<Total>(provider).Dependencies);
        Assert.Empty(Entry<Describe>(provider).Dependencies);
    }

    [Fact]
    public void The_lifetime_is_the_one_of_the_attribute_and_scoped_without()
    {
        using var provider = BuildProvider();

        Assert.Equal(ServiceLifetime.Scoped, Entry<GetNow>(provider).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Entry<Describe>(provider).Lifetime);
        Assert.Same(provider.GetRequiredService<Describe>(), provider.GetRequiredService<Describe>());
    }

    [Fact]
    public void The_metadata_of_the_delegate_is_kept()
    {
        using var provider = BuildProvider();

        var total = Entry<Total>(provider);

        Assert.Equal("numbers.total", total.Name);
        Assert.Equal("The time, described.", total.Description);
        Assert.Equal(["numbers"], total.Tags);
    }

    [Fact]
    public void A_generic_factory_is_registered_once_for_each_attribute()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(0, scope.ServiceProvider.GetRequiredService<Default<int>>()());
        Assert.Null(scope.ServiceProvider.GetRequiredService<Default<string>>()());
        Assert.Equal(ServiceLifetime.Scoped, Entry<Default<int>>(provider).Lifetime);
        Assert.Equal(ServiceLifetime.Transient, Entry<Default<string>>(provider).Lifetime);
    }

    [Fact]
    public void A_factory_can_have_more_dependencies_than_the_typed_overloads()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(36, scope.ServiceProvider.GetRequiredService<SumOfEight>()());
        Assert.Equal(8, Entry<SumOfEight>(provider).Dependencies.Count);
    }

    [Fact]
    public void A_missing_dependency_is_reported_with_the_function_that_asked_for_it()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var exception = Assert.Throws<InvalidOperationException>(() => scope.ServiceProvider.GetRequiredService<NeedsMissing>());

        Assert.Contains(typeof(IMissing).FullName!, exception.Message);
        Assert.Contains("'NeedsMissing'", exception.Message);
        Assert.IsType<InvalidOperationException>(exception.InnerException);
    }

    [Fact]
    public void A_function_written_by_hand_sits_next_to_the_generated_ones()
    {
        var services = new ServiceCollection().AddSampleServices().AddFunctions();
        services.AddFunction<Clock, Func<int>>(clock => () => clock.Now + 1).WithName("by-hand");
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(43, scope.ServiceProvider.GetRequiredService<Func<int>>()());
        Assert.Contains(provider.GetRequiredService<IFunctionCatalog>().Functions, function => function.Name == "by-hand");
    }

    [Fact]
    public void A_function_written_by_hand_is_scoped_until_given_another_lifetime()
    {
        var services = new ServiceCollection().AddSampleServices();
        services.AddFunction<Clock, Func<int>>(clock => () => clock.Now);
        services.AddFunction<Clock, Func<long>>(clock => () => clock.Now).WithLifetime(ServiceLifetime.Singleton);
        using var provider = services.BuildServiceProvider(validateScopes: true);

        Assert.Equal(ServiceLifetime.Scoped, Entry<Func<int>>(provider).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, Entry<Func<long>>(provider).Lifetime);
        Assert.Equal(ServiceLifetime.Singleton, services.Single(descriptor => descriptor.ServiceType == typeof(Func<long>)).Lifetime);
        Assert.Same(provider.GetRequiredService<Func<long>>(), provider.GetRequiredService<Func<long>>());
        Assert.Throws<InvalidOperationException>(() => provider.GetRequiredService<Func<int>>());
    }

    [Fact]
    public void The_lifetime_cannot_change_once_the_function_is_resolved_or_replaced()
    {
        var services = new ServiceCollection().AddSampleServices();
        var resolved = services.AddFunction<Clock, Func<int>>(clock => () => clock.Now).WithLifetime(ServiceLifetime.Singleton);
        var replaced = services.AddFunction<Clock, Func<long>>(clock => () => clock.Now);
        services.ReplaceFunction<Func<long>>(() => 0);
        using var provider = services.BuildServiceProvider();
        provider.GetRequiredService<Func<int>>();

        Assert.Throws<InvalidOperationException>(() => resolved.WithLifetime(ServiceLifetime.Transient));
        Assert.Throws<InvalidOperationException>(() => replaced.WithLifetime(ServiceLifetime.Transient));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ServiceCollection().AddFunction<Func<int>>(() => () => 1).WithLifetime((ServiceLifetime)7));
    }

    [Fact]
    public void A_typed_overload_takes_up_to_seven_dependencies()
    {
        var services = new ServiceCollection().AddSampleServices();
        services.AddFunction<Number<byte>, Number<short>, Number<int>, Number<long>, Number<float>, Number<double>, Number<decimal>, Func<int>>(
            (one, two, three, four, five, six, seven) =>
                () => one.Value + two.Value + three.Value + four.Value + five.Value + six.Value + seven.Value);
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();

        Assert.Equal(28, scope.ServiceProvider.GetRequiredService<Func<int>>()());
        Assert.Equal(7, Entry<Func<int>>(provider).Dependencies.Count);
    }
}
