using FunctionInjection.Generators;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace FunctionInjection.Tests;

/// <summary>The generator on source given here: what it writes, and what it refuses.</summary>
public sealed class GeneratorTests
{
    private const string Usings = """
        using System;
        using FunctionInjection;
        using Microsoft.Extensions.DependencyInjection;

        """;

    private static readonly MetadataReference[] References =
    [
        .. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path)),
    ];

    // The source is all that the generator wrote, null when nothing. A warning in it is an error, as for who treats them so.
    private static (IReadOnlyList<Diagnostic> Diagnostics, string? Source, IReadOnlyList<Diagnostic> CompilerErrors) Run(string source)
    {
        var compilation = CSharpCompilation.Create(
            "Orders",
            [CSharpSyntaxTree.ParseText(Usings + source, path: "Orders.cs", cancellationToken: TestContext.Current.CancellationToken)],
            References,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));

        CSharpGeneratorDriver.Create(new FunctionRegistrationGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var updated, out var diagnostics, TestContext.Current.CancellationToken);

        var generated = string.Concat(updated.SyntaxTrees.Skip(1));
        var errors = updated.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error
                || (diagnostic.Severity == DiagnosticSeverity.Warning && diagnostic.Location.SourceTree is { FilePath: not "Orders.cs" }))
            .ToList();
        return (diagnostics, generated.Length == 0 ? null : generated, errors);
    }

    [Fact]
    public void A_marked_factory_becomes_a_registration_with_its_parameters_as_dependencies()
    {
        var (diagnostics, source, errors) = Run("""
            namespace Shop;

            public interface IOrders;
            public delegate string GetOrder(int id);

            public static class OrderFunctions
            {
                [Function]
                public static GetOrder GetOrder(IOrders orders, TimeProvider? clock) => id => id.ToString();
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.NotNull(source);
        Assert.Contains("namespace Orders;", source);
        Assert.Contains("global::FunctionInjection.GeneratedFunctions.Add<global::Shop.GetOrder>(", source);
        Assert.Contains("static dependencies => global::Shop.OrderFunctions.GetOrder(", source);
        Assert.Contains("dependencies.Get<global::Shop.IOrders>(),", source);
        Assert.Contains("dependencies.Get<global::System.TimeProvider>()),", source);
        Assert.Contains("static (inner, pipeline) => (arg0) => pipeline.Invoke(() => inner(arg0), () => new object?[] { arg0 }),", source);
        Assert.Contains("ServiceLifetime.Scoped,", source);
        Assert.Contains("typeof(global::System.TimeProvider));", source);
    }

    [Theory]
    [InlineData("void F(int a, string b)", "(arg0, arg1) => pipeline.InvokeVoid(() => inner(arg0, arg1), () => new object?[] { arg0, arg1 })")]
    [InlineData("System.Threading.Tasks.Task F()", "() => pipeline.InvokeTask(() => inner(), static () => global::System.Array.Empty<object?>())")]
    [InlineData("System.Threading.Tasks.Task<int?> F(int a)", "(arg0) => pipeline.InvokeTaskOf(() => inner(arg0), () => new object?[] { arg0 })")]
    [InlineData("System.Threading.Tasks.ValueTask F(int a)", "(arg0) => pipeline.InvokeValueTask(() => inner(arg0), () => new object?[] { arg0 })")]
    [InlineData("System.Threading.Tasks.ValueTask<string> F(int a)", "(arg0) => pipeline.InvokeValueTaskOf(() => inner(arg0), () => new object?[] { arg0 })")]
    [InlineData("System.Collections.Generic.IAsyncEnumerable<int> F()", "() => pipeline.Invoke(() => inner(), static () => global::System.Array.Empty<object?>())")]
    public void The_wrapper_of_a_function_depends_on_what_it_returns(string signature, string wrapper)
    {
        var (diagnostics, source, errors) = Run($"public delegate {signature}; public static class C {{ [Function] public static F Make() => null!; }}");

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Contains($"static (inner, pipeline) => {wrapper},", source);
    }

    [Theory]
    [InlineData("int F(ref int a)")]
    [InlineData("int F(out int a)")]
    [InlineData("int F(System.ReadOnlySpan<char> a)")]
    [InlineData("ref int F()")]
    [InlineData("int* F()", "unsafe")]
    [InlineData("int F(int*[] a)", "unsafe")]
    public void A_signature_a_lambda_cannot_have_gets_no_wrapper(string signature, string modifier = "")
    {
        var (diagnostics, source, errors) = Run($"public {modifier} delegate {signature}; public static class C {{ [Function] public static F Make() => null!; }}");

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.DoesNotContain("pipeline", source);
        Assert.Contains("            null,", source);
    }

    [Theory]
    [InlineData("services.AddFunction<F>(() => a => a);")]
    [InlineData("services?.AddFunction<F>(provider => a => a);")]
    [InlineData("services.AddFunction<TimeProvider, F>(clock => a => a).WithName(\"f\");")]
    [InlineData("FunctionServiceCollectionExtensions.AddFunction<F>(services, () => a => a);")]
    [InlineData("services.AddFunction(Make);")]
    [InlineData("services.AddFunction<F>(() => a => a); services.AddFunction<F>(() => a => a);")]
    public void A_function_registered_by_hand_gets_its_wrapper(string call)
    {
        var (diagnostics, source, errors) = Run(
            "namespace Shop; public delegate int F(int a); public static class C { static F Make() => a => a; " +
            $"public static void Add(IServiceCollection services) {{ {call} }} }}");

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.NotNull(source);
        Assert.Contains("[global::System.Runtime.CompilerServices.ModuleInitializer]", source);
        Assert.Equal(2, source.Split("GeneratedFunctions.AddWrapper<global::Shop.F>(").Length);
        Assert.Contains("static (inner, pipeline) => (arg0) => pipeline.Invoke(() => inner(arg0), () => new object?[] { arg0 }));", source);
        Assert.DoesNotContain("AddFunctions", source);
    }

    [Theory]
    [InlineData("AddFunction<ByHand>(() => () => 2)")]
    [InlineData("AddFunction<Marked, ByHand>(marked => () => marked())")]
    [InlineData("AddFunction(provider => Make(provider.GetRequiredService<Marked>()))")]
    public void A_function_registered_by_hand_after_the_generated_ones_gets_its_wrapper(string call)
    {
        var (diagnostics, source, errors) = Run($$"""
            using Orders;

            public delegate int Marked();
            public delegate int ByHand();

            public static class C
            {
                [Function] public static Marked Marked() => () => 1;

                private static ByHand Make(Marked marked) => () => marked();

                public static void Add(IServiceCollection services) => services.AddFunctions().{{call}};
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Contains("GeneratedFunctions.Add<global::Marked>(", source);
        Assert.Contains("GeneratedFunctions.AddWrapper<global::ByHand>(", source);
    }

    [Theory]
    [InlineData("public delegate int F(ref int a); public static class C { public static void Add(IServiceCollection services) => services.AddFunction<F>(() => null!); }")]
    [InlineData("public delegate int F(ReadOnlySpan<char> a); public static class C { public static void Add(IServiceCollection services) => services.AddFunction<F>(() => null!); }")]
    [InlineData("public static class C { private delegate int F(); public static void Add(IServiceCollection services) => services.AddFunction<F>(() => null!); }")]
    [InlineData("public static class C { private sealed class P; public static void Add(IServiceCollection services) => services.AddFunction<Func<P[]>>(() => null!); }")]
    [InlineData("file delegate int F(); public static class C { public static void Add(IServiceCollection services) => services.AddFunction<F>(() => null!); }")]
    [InlineData("file static class C { public delegate int F(); public static void Add(IServiceCollection services) => services.AddFunction<F>(() => null!); }")]
    [InlineData("public static class C { public static void Add<T>(IServiceCollection services) => services.AddFunction<Func<T>>(() => null!); }")]
    [InlineData("public static class C { static Func<T> Make<T>(T value) => () => value; public static void Add(IServiceCollection services) => services.AddFunction(() => Make(new { Id = 1 })); }")]
    [InlineData("public static class Other { public static void AddFunction<T>(this string text) { } } public static class C { public static void Add() => \"\".AddFunction<Func<int>>(); }")]
    public void A_function_whose_wrapper_cannot_be_written_is_left_as_it_is(string source)
    {
        var (diagnostics, generated, errors) = Run(source);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Null(generated);
    }

    [Theory]
    [InlineData("Obsolete", "CS0612")]
    [InlineData("System.Diagnostics.CodeAnalysis.Experimental(\"NEW01\")", "NEW01")]
    public void The_wrapper_of_a_delegate_with_a_warning_gives_no_other_warning(string attribute, string warning)
    {
        var (diagnostics, source, errors) = Run($$"""
            [{{attribute}}] public delegate int F();

            #pragma warning disable {{warning}}
            public static class C { public static void Add(IServiceCollection services) => services.AddFunction<F>(() => () => 1); }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Contains("GeneratedFunctions.AddWrapper<global::F>(", source);
    }

    [Fact]
    public void Nothing_is_written_without_a_marked_factory()
    {
        var (diagnostics, source, _) = Run("public static class Empty;");

        Assert.Empty(diagnostics);
        Assert.Null(source);
    }

    [Fact]
    public void The_output_does_not_depend_on_the_order_of_the_declarations()
    {
        const string First = "public delegate int A(); public static partial class F { [Function] public static A A() => () => 1; }";
        const string Second = "public delegate int B(); public static partial class F { [Function] public static B B() => () => 2; }";

        Assert.Equal(Run(First + Second).Source, Run(Second + First).Source);
    }

    [Theory]
    [InlineData("FI001", "public delegate int F(); public class C { [Function] public F Make() => () => 1; }")]
    [InlineData("FI002", "public static class C { [Function] public static int Make() => 1; }")]
    [InlineData("FI003", "public delegate int F(); public static class C { [Function] private static F Make() => () => 1; }")]
    [InlineData("FI003", "public delegate int F(); public static class C<T> { [Function] public static F Make() => () => 1; }")]
    [InlineData("FI004", "public delegate int F(); public static class C { [Function] public static F Make(ref int seed) => () => 1; }")]
    [InlineData("FI005", "public delegate T F<T>(); public static class C { [Function] public static F<T> Make<T>() => () => default!; }")]
    [InlineData("FI005", "public delegate int F(); public static class C { [Function(typeof(int))] public static F Make() => () => 1; }")]
    [InlineData("FI006", "public delegate int F(); public static class C { [Function] public static F One() => () => 1; [Function] public static F Two() => () => 2; }")]
    [InlineData("FI007", "namespace A { public delegate int F(); } namespace B { public delegate int F(); } public static class C { [Function] public static A.F One() => () => 1; [Function] public static B.F Two() => () => 2; }")]
    [InlineData("FI007", "[FunctionMetadata(Name = \"G\")] public delegate int F(); public delegate int G(); public static class C { [Function] public static F One() => () => 1; [Function] public static G Two() => () => 2; }")]
    public void A_factory_that_cannot_be_registered_is_a_compile_error(string id, string source)
    {
        var (diagnostics, _, _) = Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Orders.cs", diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void A_declared_registration_method_gets_the_registrations_as_its_body()
    {
        var (diagnostics, source, errors) = Run("""
            namespace Shop.Ordering;

            public delegate int CountOrders();

            public static class OrderFunctions
            {
                [Function]
                internal static CountOrders CountOrders() => () => 0;
            }

            public static partial class OrderingServices
            {
                [FunctionRegistrations]
                public static partial IServiceCollection AddOrdering(this IServiceCollection services);
            }
            """);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.NotNull(source);
        Assert.Contains("namespace Shop.Ordering;", source);
        Assert.Contains("static partial class OrderingServices", source);
        Assert.Contains(
            "public static partial global::Microsoft.Extensions.DependencyInjection.IServiceCollection AddOrdering(" +
            "this global::Microsoft.Extensions.DependencyInjection.IServiceCollection services)",
            source);
        Assert.Contains("GeneratedFunctions.TryAddAssembly(services, typeof(global::Shop.Ordering.OrderingServices).Assembly)", source);
        Assert.Contains("GeneratedFunctions.Add<global::Shop.Ordering.CountOrders>(", source);
        Assert.DoesNotContain("AddFunctions", source);
    }

    [Theory]
    [InlineData("public static partial class S { [FunctionRegistrations] internal static partial void Register(IServiceCollection services); }")]
    [InlineData("public static partial class S { [FunctionRegistrations] private static partial IServiceCollection? Add(this IServiceCollection? @this); }")]
    [InlineData("public partial class S { [FunctionRegistrations] public static partial IServiceCollection Add(IServiceCollection services); }")]
    [InlineData("public partial record S { [FunctionRegistrations] public static partial void Add(IServiceCollection services); }")]
    public void A_registration_method_keeps_the_shape_it_was_declared_with(string declaration)
    {
        var (diagnostics, source, errors) = Run(
            "public delegate int F(); public static class C { [Function] public static F Make() => () => 1; } " + declaration);

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Contains("GeneratedFunctions.Add<global::F>(", source);
    }

    [Fact]
    public void A_declared_registration_method_gets_a_body_with_nothing_to_register()
    {
        var (diagnostics, source, errors) = Run(
            "public static partial class S { [FunctionRegistrations] public static partial IServiceCollection Add(this IServiceCollection services); }");

        Assert.Empty(diagnostics);
        Assert.Empty(errors);
        Assert.Contains("TryAddAssembly", source);
    }

    [Theory]
    [InlineData("FI008", "public partial class S { [FunctionRegistrations] public partial void Add(IServiceCollection services); }")]
    [InlineData("FI008", "public static class S { [FunctionRegistrations] public static IServiceCollection Add(this IServiceCollection services) => services; }")]
    [InlineData("FI008", "public static partial class S { [FunctionRegistrations] public static partial IServiceCollection Add<T>(this IServiceCollection services); }")]
    [InlineData("FI008", "public static partial class S { [FunctionRegistrations] public static partial void Add(int services); }")]
    [InlineData("FI008", "public static partial class S { [FunctionRegistrations] public static partial int Add(IServiceCollection services); }")]
    [InlineData("FI008", "public static partial class O { public static partial class S { [FunctionRegistrations] public static partial void Add(IServiceCollection services); } }")]
    [InlineData("FI008", "public partial class S<T> { [FunctionRegistrations] public static partial void Add(IServiceCollection services); }")]
    [InlineData("FI009", "public static partial class S { [FunctionRegistrations] public static partial void One(IServiceCollection services); [FunctionRegistrations] public static partial void Two(IServiceCollection services); }")]
    public void A_registration_method_that_cannot_be_written_is_a_compile_error(string id, string source)
    {
        var (diagnostics, _, _) = Run(source);

        var diagnostic = Assert.Single(diagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Equal("Orders.cs", diagnostic.Location.GetLineSpan().Path);
    }

    [Fact]
    public void A_refused_factory_does_not_stop_the_others()
    {
        var (diagnostics, source, errors) = Run("""
            public delegate int Good();
            public delegate int Bad();

            public static class C
            {
                [Function] public static Good Good() => () => 1;
                [Function] private static Bad Bad() => () => 2;
            }
            """);

        Assert.Equal("FI003", Assert.Single(diagnostics).Id);
        Assert.Empty(errors);
        Assert.Contains("GeneratedFunctions.Add<global::Good>(", source);
        Assert.DoesNotContain("global::Bad", source);
    }
}
