using FunctionInjection;
using Microsoft.Extensions.DependencyInjection;

namespace Greetings;

public delegate string Greet(string name);

/// <summary>Internal to this project: its own registration reaches it, another project could not.</summary>
internal delegate int CountGreetings();

public sealed class GreetingBook
{
    public int Count { get; set; }
}

public static class GreetingFunctions
{
    [Function]
    public static Greet Greet(GreetingBook book) => name =>
    {
        book.Count++;
        return $"Hello, {name}";
    };

    [Function]
    internal static CountGreetings CountGreetings(GreetingBook book) => () => book.Count;
}

/// <summary>What a project with functions offers the others: its services, then its functions.</summary>
public static partial class GreetingServices
{
    public static IServiceCollection AddGreetings(this IServiceCollection services) =>
        services.AddSingleton<GreetingBook>().AddGreetingFunctions();

    [FunctionRegistrations]
    private static partial IServiceCollection AddGreetingFunctions(this IServiceCollection services);
}
