using System.ComponentModel;
using Microsoft.Extensions.DependencyInjection;

namespace FunctionInjection.Tests;

// The functions of this assembly: the generator writes their registrations in AddFunctions.

public sealed class Clock
{
    public int Now => 42;
}

public sealed record Number<T>(int Value);

/// <summary>What the functions without a result leave behind.</summary>
public sealed class Journal
{
    public List<string> Entries { get; } = [];
}

public interface IMissing;

/// <summary>One for each scope: a function that depends on it is created in a scope, or not at all.</summary>
public sealed class Visit
{
    public Guid Id { get; } = Guid.NewGuid();
}

public sealed record OrderInfo(int Number, Guid Visit);

public delegate int GetNow();

[FunctionMetadata(Description = "Describes a number.", Tags = ["tool"])]
public delegate string Describe(int value);

[FunctionMetadata(Name = "numbers.total", Description = "The time, described.", Tags = ["numbers"])]
public delegate string Total();

public delegate T? Default<T>();

public delegate int SumOfEight();

public delegate int NeedsMissing();

[FunctionMetadata(Name = "orders.find", Description = "Finds an order by its number.", Tags = ["tool"])]
public delegate Task<OrderInfo?> FindOrder([Description("The number of the order.")] int number, CancellationToken cancellationToken);

// One for each kind of result a decorator can meet.

public delegate Task<int> AddAsync(int left, int right);

public delegate Task Touch(string what);

public delegate void Reset();

public delegate ValueTask<string> Echo(string text);

public delegate ValueTask Flush();

[FunctionMetadata(Tags = ["audited"])]
public delegate int Audited(int value);

public delegate Task<int> Fail();

/// <summary>A ref struct cannot be captured by a lambda: this function is never decorated.</summary>
public delegate int Length(ReadOnlySpan<char> text);

public static class SampleFunctions
{
    [Function]
    public static GetNow GetNow(Clock clock) => () => clock.Now;

    [Function(Lifetime = ServiceLifetime.Singleton)]
    public static Describe Describe() => value => $"#{value}";

    [Function]
    public static Total Total(GetNow getNow, Describe describe) => () => describe(getNow());

    [Function(typeof(int))]
    [Function(typeof(string), Lifetime = ServiceLifetime.Transient)]
    public static Default<T> Default<T>() => () => default;

    [Function]
    public static SumOfEight SumOfEight(
        Number<byte> one,
        Number<short> two,
        Number<int> three,
        Number<long> four,
        Number<float> five,
        Number<double> six,
        Number<decimal> seven,
        Number<char> eight) =>
        () => one.Value + two.Value + three.Value + four.Value + five.Value + six.Value + seven.Value + eight.Value;

    [Function]
    internal static NeedsMissing NeedsMissing(IMissing? missing) => () => 0;

    [Function]
    public static FindOrder FindOrder(Visit visit) => async (number, cancellationToken) =>
    {
        await Task.Yield();
        return number > 0 ? new OrderInfo(number, visit.Id) : null;
    };

    [Function]
    public static AddAsync AddAsync() => async (left, right) =>
    {
        await Task.Yield();
        return left + right;
    };

    [Function]
    public static Touch Touch(Journal journal) => async what =>
    {
        await Task.Yield();
        journal.Entries.Add($"touch {what}");
    };

    [Function]
    public static Reset Reset(Journal journal) => () => journal.Entries.Add("reset");

    [Function]
    public static Echo Echo() => text => ValueTask.FromResult(text);

    [Function]
    public static Flush Flush(Journal journal) => () =>
    {
        journal.Entries.Add("flush");
        return ValueTask.CompletedTask;
    };

    [Function]
    public static Audited Audited() => value => value * 2;

    [Function]
    public static Fail Fail() => async () =>
    {
        await Task.Yield();
        throw new InvalidOperationException("It fails.");
    };

    [Function]
    public static Length Length() => text => text.Length;

    public static IServiceCollection AddSampleServices(this IServiceCollection services) => services
        .AddSingleton<Clock>()
        .AddSingleton<Journal>()
        .AddScoped<Visit>()
        .AddSingleton(new Number<byte>(1))
        .AddSingleton(new Number<short>(2))
        .AddSingleton(new Number<int>(3))
        .AddSingleton(new Number<long>(4))
        .AddSingleton(new Number<float>(5))
        .AddSingleton(new Number<double>(6))
        .AddSingleton(new Number<decimal>(7))
        .AddSingleton(new Number<char>(8));
}
