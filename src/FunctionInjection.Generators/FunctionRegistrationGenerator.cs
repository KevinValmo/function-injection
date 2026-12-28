using System.Collections.Immutable;
using System.Text;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace FunctionInjection.Generators;

/// <summary>
/// Writes the registration of an assembly: one registration for each factory method marked with
/// <c>[Function]</c>, with the method's parameters as dependencies. It is the body of the partial method
/// marked with <c>[FunctionRegistrations]</c>, or else an internal <c>AddFunctions</c>. For the functions
/// registered by hand, with <c>AddFunction</c>, it writes the wrapper that lets decorators in front of them.
/// </summary>
[Generator]
public sealed class FunctionRegistrationGenerator : IIncrementalGenerator
{
    private const string FunctionAttribute = "FunctionInjection.FunctionAttribute";
    private const string FunctionMetadataAttribute = "FunctionInjection.FunctionMetadataAttribute";
    private const string FunctionRegistrationsAttribute = "FunctionInjection.FunctionRegistrationsAttribute";
    private const string RegistrationByHand = "FunctionInjection.FunctionServiceCollectionExtensions";
    private const string AddFunction = "AddFunction";
    private const string Generated = "global::FunctionInjection.GeneratedFunctions";
    private const string ServiceCollectionType = "Microsoft.Extensions.DependencyInjection.IServiceCollection";
    // The version of the generator that wrote the code, as the attribute asks.
    private static readonly string GeneratedCode =
        $"global::System.CodeDom.Compiler.GeneratedCode(\"FunctionInjection.Generators\", \"{typeof(FunctionRegistrationGenerator).Assembly.GetName().Version}\")";
    private const string ServiceLifetime = "global::Microsoft.Extensions.DependencyInjection.ServiceLifetime";

    /// <inheritdoc/>
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        var results = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                FunctionAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (context, _) => new EquatableArray<ParseResult>(Parse(context)))
            .SelectMany(static (results, _) => results)
            .Collect()
            .Select(static (results, _) => new EquatableArray<ParseResult>(results));

        // The generated class goes in the root namespace of the project, where Program.cs finds it.
        var rootNamespace = context.AnalyzerConfigOptionsProvider.Select(static (options, _) =>
            options.GlobalOptions.TryGetValue("build_property.RootNamespace", out var value) ? value : null);
        var assemblyName = context.CompilationProvider.Select(static (compilation, _) => compilation.AssemblyName);

        // The partial method the project declared for its registration, if any.
        var methods = context.SyntaxProvider
            .ForAttributeWithMetadataName(
                FunctionRegistrationsAttribute,
                static (node, _) => node is MethodDeclarationSyntax,
                static (context, _) => ParseRegistrationMethod(context))
            .Collect()
            .Select(static (methods, _) => new EquatableArray<RegistrationMethodResult>(methods));

        context.RegisterSourceOutput(
            results.Combine(methods).Combine(rootNamespace).Combine(assemblyName),
            static (context, input) => Emit(context, input.Left.Left.Left, input.Left.Left.Right, input.Left.Right ?? input.Right));

        // The functions registered by hand: each delegate type once, in an order that does not depend on the files.
        var wrappers = context.SyntaxProvider
            .CreateSyntaxProvider(
                static (node, _) => node is InvocationExpressionSyntax call && CalledName(call)?.Identifier.ValueText == AddFunction,
                static (context, cancellationToken) => ParseCall(context, cancellationToken))
            .Collect()
            .Select(static (wrappers, _) => new EquatableArray<WrapperModel>(
            [
                .. wrappers
                    .OfType<WrapperModel>()
                    .Distinct()
                    .OrderBy(wrapper => wrapper.DelegateType, StringComparer.Ordinal),
            ]));

        context.RegisterSourceOutput(wrappers, static (context, wrappers) =>
        {
            if (wrappers.Count > 0)
            {
                context.AddSource("FunctionWrappers.g.cs", RenderWrappers(wrappers));
            }
        });
    }

    // The name in services.AddFunction<F>(...), services?.AddFunction<F>(...) and AddFunction<F>(services, ...).
    private static SimpleNameSyntax? CalledName(InvocationExpressionSyntax call) => call.Expression switch
    {
        MemberAccessExpressionSyntax access => access.Name,
        MemberBindingExpressionSyntax binding => binding.Name,
        SimpleNameSyntax name => name,
        _ => null,
    };

    private static WrapperModel? ParseCall(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        // A call that follows code still to be generated, as in services.AddFunctions().AddFunction<F>(...), means
        // nothing to the compiler yet: the same call is then read on services of its own.
        var call = (InvocationExpressionSyntax)context.Node;
        var model = context.SemanticModel;
        var symbol = model.GetSymbolInfo(call, cancellationToken).Symbol
            ?? model.GetSpeculativeSymbolInfo(call.SpanStart, OnServices(call), SpeculativeBindingOption.BindAsExpression).Symbol;
        if (symbol is not IMethodSymbol method || method.ContainingType.ToDisplayString() != RegistrationByHand)
        {
            return null;
        }

        // The function is the last type argument, written in the call or inferred from the factory.
        var delegateType = method.TypeArguments.Last();
        return CanBeNamed(delegateType, model.Compilation) && InterceptExpression(delegateType) is { } intercept
            ? new WrapperModel(FullName(delegateType), intercept)
            : null;
    }

    private static InvocationExpressionSyntax OnServices(InvocationExpressionSyntax call) =>
        SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.ParseExpression($"global::{RegistrationByHand}"),
                CalledName(call)!),
            call.ArgumentList.WithArguments(call.ArgumentList.Arguments.Insert(
                0,
                SyntaxFactory.Argument(SyntaxFactory.ParseExpression($"default(global::{ServiceCollectionType})!")))));

    // Whether the generated code can write the type: it is in a file of its own, outside of any class or method.
    private static bool CanBeNamed(ITypeSymbol type, Compilation compilation) => type switch
    {
        INamedTypeSymbol named =>
            named is { TypeKind: not TypeKind.Error, IsAnonymousType: false, IsFileLocal: false }
            && compilation.IsSymbolAccessibleWithin(named, compilation.Assembly)
            && (named.ContainingType is null || CanBeNamed(named.ContainingType, compilation))
            && named.TypeArguments.All(argument => CanBeNamed(argument, compilation)),
        IArrayTypeSymbol array => CanBeNamed(array.ElementType, compilation),
        IDynamicTypeSymbol => true,
        _ => false,
    };

    private static RegistrationMethodResult ParseRegistrationMethod(GeneratorAttributeSyntaxContext context)
    {
        var method = (IMethodSymbol)context.TargetSymbol;
        var declaration = (MethodDeclarationSyntax)context.TargetNode;
        var location = LocationInfo.From(method.Locations.FirstOrDefault());
        var displayName = method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);

        RegistrationMethodResult Failure(string reason) =>
            new(null, new DiagnosticInfo(Diagnostics.RegistrationMethodShape, location, new EquatableArray<string>([displayName, reason])));

        if (!method.IsStatic)
        {
            return Failure("is not static");
        }

        if (!declaration.Modifiers.Any(SyntaxKind.PartialKeyword) || declaration.Body is not null || declaration.ExpressionBody is not null)
        {
            return Failure("is not a partial method without a body");
        }

        if (method.IsGenericMethod)
        {
            return Failure("is generic");
        }

        if (method.Parameters.Length != 1 || method.Parameters[0].RefKind != RefKind.None || !IsServiceCollection(method.Parameters[0].Type))
        {
            return Failure("does not take one IServiceCollection");
        }

        if (method.ReturnsByRef || method.ReturnsByRefReadonly || !(method.ReturnsVoid || IsServiceCollection(method.ReturnType)))
        {
            return Failure("returns neither IServiceCollection nor void");
        }

        var type = method.ContainingType;
        if (type.TypeKind != TypeKind.Class || type.IsGenericType || type.ContainingType is not null)
        {
            return Failure("is not in a class that is not generic or nested");
        }

        // The other part of the method has the same modifiers, in the same order, and the same signature.
        var parameter = method.Parameters[0];
        var signature =
            $"{string.Join(" ", declaration.Modifiers.Select(modifier => modifier.Text))} " +
            $"{(method.ReturnsVoid ? "void" : WithNullability(method.ReturnType))} {Identifier(method.Name)}(" +
            $"{(method.IsExtensionMethod ? "this " : "")}{WithNullability(parameter.Type)} {Identifier(parameter.Name)})";

        return new RegistrationMethodResult(
            new RegistrationMethodModel(
                DisplayName: displayName,
                Namespace: type.ContainingNamespace.IsGlobalNamespace
                    ? null
                    : type.ContainingNamespace.ToDisplayString(
                        SymbolDisplayFormat.FullyQualifiedFormat.WithGlobalNamespaceStyle(SymbolDisplayGlobalNamespaceStyle.Omitted)),
                ContainingType: FullName(type),
                TypeDeclaration: $"{(type.IsStatic ? "static " : "")}partial {(type.IsRecord ? "record" : "class")} {Identifier(type.Name)}",
                Signature: signature,
                Parameter: Identifier(parameter.Name),
                ReturnsServices: !method.ReturnsVoid,
                Location: location),
            null);
    }

    private static bool IsServiceCollection(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString() == ServiceCollectionType;

    // The nullable annotation is kept: both parts of a partial method must agree on it.
    private static string WithNullability(ITypeSymbol type) =>
        type.ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat.AddMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.IncludeNullableReferenceTypeModifier));

    private static string Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name;

    private static ImmutableArray<ParseResult> Parse(GeneratorAttributeSyntaxContext context)
    {
        var method = (IMethodSymbol)context.TargetSymbol;
        var location = LocationInfo.From(method.Locations.FirstOrDefault());
        var methodName = method.ToDisplayString(SymbolDisplayFormat.CSharpShortErrorMessageFormat);

        ParseResult Failure(DiagnosticDescriptor descriptor, LocationInfo? where, params string[] arguments) =>
            new(null, new DiagnosticInfo(descriptor, where, new EquatableArray<string>([methodName, .. arguments])));

        if (!method.IsStatic)
        {
            return [Failure(Diagnostics.NotStatic, location)];
        }

        if (method.ReturnType.TypeKind != TypeKind.Delegate)
        {
            return [Failure(Diagnostics.NotADelegate, location, method.ReturnType.ToDisplayString())];
        }

        if (!IsReachable(method))
        {
            return [Failure(Diagnostics.NotAccessible, location)];
        }

        if (method.Parameters.FirstOrDefault(parameter => parameter.RefKind != RefKind.None) is { } byReference)
        {
            return [Failure(Diagnostics.ByReferenceParameter, location, byReference.Name)];
        }

        var results = ImmutableArray.CreateBuilder<ParseResult>();
        foreach (var attribute in context.Attributes)
        {
            var attributeLocation = LocationInfo.From(attribute.ApplicationSyntaxReference?.GetSyntax().GetLocation()) ?? location;
            var typeArguments = attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Kind == TypedConstantKind.Array
                ? attribute.ConstructorArguments[0].Values.Select(value => value.Value as ITypeSymbol).ToArray()
                : [];

            if (typeArguments.Length != method.TypeParameters.Length)
            {
                results.Add(Failure(
                    Diagnostics.TypeArguments,
                    attributeLocation,
                    method.TypeParameters.Length.ToString(),
                    typeArguments.Length.ToString()));
                continue;
            }

            // A typeof the compiler could not bind: it has already said so.
            if (typeArguments.Any(type => type is null or IErrorTypeSymbol))
            {
                continue;
            }

            var closed = method.IsGenericMethod ? method.Construct(typeArguments!) : method;
            var lifetime = attribute.NamedArguments
                .Where(argument => argument.Key == "Lifetime")
                .Select(argument => argument.Value.Value is int value ? LifetimeName(value) : null)
                .FirstOrDefault() ?? "Scoped";

            results.Add(new ParseResult(
                new FunctionModel(
                    DelegateType: FullName(closed.ReturnType),
                    Name: CatalogName(closed.ReturnType),
                    Factory: FactoryExpression(closed),
                    Dependencies: new EquatableArray<string>([.. closed.Parameters.Select(parameter => FullName(parameter.Type))]),
                    Intercept: InterceptExpression(closed.ReturnType),
                    Lifetime: lifetime,
                    Location: attributeLocation),
                null));
        }

        return results.ToImmutable();
    }

    // The generated class is internal to the same assembly: it reaches what is public or internal.
    private static bool IsReachable(IMethodSymbol method)
    {
        static bool Visible(Accessibility accessibility) =>
            accessibility is Accessibility.Public or Accessibility.Internal or Accessibility.ProtectedOrInternal;

        if (!Visible(method.DeclaredAccessibility))
        {
            return false;
        }

        for (var type = method.ContainingType; type is not null; type = type.ContainingType)
        {
            if (!Visible(type.DeclaredAccessibility) || type.IsGenericType)
            {
                return false;
            }
        }

        return true;
    }

    private static string LifetimeName(int value) => value switch
    {
        0 => "Singleton",
        1 => "Scoped",
        2 => "Transient",
        _ => "Scoped",
    };

    // Nullable annotations are left out: IClock? and IClock are the same service.
    private static string FullName(ITypeSymbol type) =>
        type.WithNullableAnnotation(NullableAnnotation.None).ToDisplayString(SymbolDisplayFormat.FullyQualifiedFormat);

    private static string FactoryExpression(IMethodSymbol method)
    {
        var typeArguments = method.IsGenericMethod
            ? $"<{string.Join(", ", method.TypeArguments.Select(FullName))}>"
            : "";
        return $"{FullName(method.ContainingType)}.{method.Name}{typeArguments}";
    }

    // A lambda with the signature of the function, which sends the call through the pipeline of its
    // decorators: the method of the pipeline depends on what the function returns. Null when a lambda
    // cannot have that signature.
    private static string? InterceptExpression(ITypeSymbol delegateType)
    {
        if (delegateType is not INamedTypeSymbol { DelegateInvokeMethod: { } invoke }
            || invoke.ReturnsByRef
            || invoke.ReturnsByRefReadonly
            || invoke.ReturnType.IsRefLikeType
            || HasPointers(invoke.ReturnType)
            || invoke.Parameters.Any(parameter =>
                parameter.RefKind != RefKind.None
                || parameter.Type.IsRefLikeType
                || HasPointers(parameter.Type)))
        {
            return null;
        }

        var names = string.Join(", ", invoke.Parameters.Select((_, index) => $"arg{index}"));
        var arguments = invoke.Parameters.Length == 0
            ? "static () => global::System.Array.Empty<object?>()"
            : $"() => new object?[] {{ {names} }}";
        var method = invoke.ReturnsVoid
            ? "InvokeVoid"
            : invoke.ReturnType.OriginalDefinition.ToDisplayString() switch
            {
                "System.Threading.Tasks.Task" => "InvokeTask",
                "System.Threading.Tasks.Task<TResult>" => "InvokeTaskOf",
                "System.Threading.Tasks.ValueTask" => "InvokeValueTask",
                "System.Threading.Tasks.ValueTask<TResult>" => "InvokeValueTaskOf",
                _ => "Invoke",
            };

        return $"static (inner, pipeline) => ({names}) => pipeline.{method}(() => inner({names}), {arguments})";
    }

    // A lambda that takes or returns pointers, or arrays of them, has to be in unsafe code.
    private static bool HasPointers(ITypeSymbol type) => type switch
    {
        IPointerTypeSymbol or IFunctionPointerTypeSymbol => true,
        IArrayTypeSymbol array => HasPointers(array.ElementType),
        INamedTypeSymbol named => named.TypeArguments.Any(HasPointers),
        _ => false,
    };

    // The name the catalog gives the function at run time: the one of [FunctionMetadata], or the
    // delegate type name with its type arguments (Func<Int32, String>).
    private static string CatalogName(ITypeSymbol delegateType)
    {
        var name = delegateType.GetAttributes()
            .Where(attribute => attribute.AttributeClass?.ToDisplayString() == FunctionMetadataAttribute)
            .SelectMany(attribute => attribute.NamedArguments)
            .Where(argument => argument.Key == "Name")
            .Select(argument => (argument.Value.Value as string)?.Trim())
            .FirstOrDefault();

        return string.IsNullOrEmpty(name) ? TypeName(delegateType) : name!;
    }

    private static string TypeName(ITypeSymbol type) => type switch
    {
        INamedTypeSymbol { IsGenericType: true } generic =>
            $"{generic.Name}<{string.Join(", ", generic.TypeArguments.Select(TypeName))}>",
        IArrayTypeSymbol array => $"{TypeName(array.ElementType)}[{new string(',', array.Rank - 1)}]",
        _ => type.MetadataName,
    };

    private static void Emit(
        SourceProductionContext context,
        EquatableArray<ParseResult> results,
        EquatableArray<RegistrationMethodResult> methods,
        string? rootNamespace)
    {
        foreach (var diagnostic in results.Select(result => result.Diagnostic).Concat(methods.Select(method => method.Diagnostic)))
        {
            if (diagnostic is not null)
            {
                context.ReportDiagnostic(diagnostic.ToDiagnostic());
            }
        }

        // The first one in the order of the files registers the functions; the others are errors.
        var declared = methods
            .Select(method => method.Method)
            .OfType<RegistrationMethodModel>()
            .OrderBy(method => method.Location?.FilePath ?? "", StringComparer.Ordinal)
            .ThenBy(method => method.Location?.TextSpan.Start ?? 0)
            .ToList();
        foreach (var other in declared.Skip(1))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Diagnostics.DuplicateRegistrationMethod,
                other.Location?.ToLocation(),
                other.DisplayName,
                declared[0].DisplayName));
        }

        // A declared method needs its body even when there is nothing to register.
        if (results.Count == 0 && declared.Count == 0)
        {
            return;
        }

        // The order of the output does not depend on the order the files are compiled in.
        var functions = results
            .Select(result => result.Function)
            .OfType<FunctionModel>()
            .OrderBy(function => function.DelegateType, StringComparer.Ordinal)
            .ThenBy(function => function.Factory, StringComparer.Ordinal)
            .ToList();

        var registered = new List<FunctionModel>();
        var byType = new Dictionary<string, FunctionModel>(StringComparer.Ordinal);
        var byName = new Dictionary<string, FunctionModel>(StringComparer.Ordinal);
        foreach (var function in functions)
        {
            if (byType.TryGetValue(function.DelegateType, out var sameType))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.DuplicateFunction,
                    function.Location?.ToLocation(),
                    Short(function.DelegateType),
                    Short(sameType.Factory)));
                continue;
            }

            if (byName.TryGetValue(function.Name, out var sameName))
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Diagnostics.DuplicateName,
                    function.Location?.ToLocation(),
                    function.Name,
                    Short(sameName.DelegateType),
                    Short(function.DelegateType)));
                continue;
            }

            byType.Add(function.DelegateType, function);
            byName.Add(function.Name, function);
            registered.Add(function);
        }

        context.AddSource(
            "FunctionRegistrations.g.cs",
            declared.Count > 0 ? RenderDeclared(registered, declared[0]) : RenderDefault(registered, rootNamespace));
    }

    private static string Short(string fullName) => fullName.Replace("global::", "");

    private static string RenderDefault(List<FunctionModel> functions, string? rootNamespace)
    {
        var source = Header(Namespace(rootNamespace));
        source.AppendLine("/// <summary>The functions of this assembly: the factory methods marked with <c>[Function]</c>.</summary>");
        source.AppendLine($"[{GeneratedCode}]");
        source.AppendLine("internal static class FunctionRegistrations");
        source.AppendLine("{");
        source.AppendLine($"    /// <summary>Registers the {functions.Count} function(s) marked with <c>[Function]</c> in this assembly, once however many times it is called.</summary>");
        source.AppendLine($"    public static global::{ServiceCollectionType} AddFunctions(this global::{ServiceCollectionType} services)");
        AppendBody(source, functions, "services", "typeof(FunctionRegistrations)", returnsServices: true);
        source.AppendLine("}");
        return source.ToString();
    }

    private static string RenderDeclared(List<FunctionModel> functions, RegistrationMethodModel method)
    {
        var source = Header(method.Namespace);
        source.AppendLine(method.TypeDeclaration);
        source.AppendLine("{");
        source.AppendLine($"    [{GeneratedCode}]");
        source.AppendLine($"    {method.Signature}");
        AppendBody(source, functions, method.Parameter, $"typeof({method.ContainingType})", method.ReturnsServices);
        source.AppendLine("}");
        return source.ToString();
    }

    // In a class only this file sees, run by the runtime before any other code of the assembly. No warnings: the
    // project has already answered for a delegate that is obsolete or experimental, where it registers it.
    private static string RenderWrappers(EquatableArray<WrapperModel> wrappers)
    {
        var source = Header(null);
        source.AppendLine("#pragma warning disable");
        source.AppendLine();
        source.AppendLine("/// <summary>What puts decorators in front of the functions this assembly registers by hand, with <c>AddFunction</c>.</summary>");
        source.AppendLine($"[{GeneratedCode}]");
        source.AppendLine("file static class FunctionWrappers");
        source.AppendLine("{");
        source.AppendLine("    [global::System.Runtime.CompilerServices.ModuleInitializer]");
        source.AppendLine("    internal static void Add()");
        source.AppendLine("    {");
        foreach (var wrapper in wrappers)
        {
            source.AppendLine($"        {Generated}.AddWrapper<{wrapper.DelegateType}>(");
            source.AppendLine($"            {wrapper.Intercept});");
        }

        source.AppendLine("    }");
        source.AppendLine("}");
        return source.ToString();
    }

    private static StringBuilder Header(string? @namespace)
    {
        var source = new StringBuilder();
        source.AppendLine("// <auto-generated/>");
        source.AppendLine("#nullable enable");
        source.AppendLine();
        if (@namespace is not null)
        {
            source.AppendLine($"namespace {@namespace};");
            source.AppendLine();
        }

        return source;
    }

    // The registrations, once for each assembly: a project that two others need can be registered by both.
    private static void AppendBody(StringBuilder source, List<FunctionModel> functions, string services, string anchor, bool returnsServices)
    {
        var done = returnsServices ? $"return {services};" : "return;";
        source.AppendLine("    {");
        source.AppendLine($"        global::System.ArgumentNullException.ThrowIfNull({services});");
        source.AppendLine($"        if (!{Generated}.TryAddAssembly({services}, {anchor}.Assembly))");
        source.AppendLine("        {");
        source.AppendLine($"            {done}");
        source.AppendLine("        }");

        foreach (var function in functions)
        {
            var arguments = function.Dependencies.Select(dependency => $"dependencies.Get<{dependency}>()").ToList();
            var types = function.Dependencies.Select(dependency => $"typeof({dependency})").ToList();

            source.AppendLine();
            source.AppendLine($"        {Generated}.Add<{function.DelegateType}>(");
            source.AppendLine($"            {services},");
            source.AppendLine(arguments.Count == 0
                ? $"            static dependencies => {function.Factory}(),"
                : $"            static dependencies => {function.Factory}(");
            for (var index = 0; index < arguments.Count; index++)
            {
                source.AppendLine($"                {arguments[index]}{(index < arguments.Count - 1 ? "," : "),")}");
            }

            source.AppendLine($"            {function.Intercept ?? "null"},");
            source.Append($"            {ServiceLifetime}.{function.Lifetime}");
            foreach (var type in types)
            {
                source.AppendLine(",");
                source.Append($"            {type}");
            }

            source.AppendLine(");");
        }

        if (returnsServices)
        {
            source.AppendLine();
            source.AppendLine($"        {done}");
        }

        source.AppendLine("    }");
    }

    // The root namespace of the project, or its assembly name, when they can be written as a namespace.
    private static string? Namespace(string? rootNamespace)
    {
        if (string.IsNullOrWhiteSpace(rootNamespace))
        {
            return null;
        }

        var parts = rootNamespace!.Trim().Split('.');
        return parts.All(Microsoft.CodeAnalysis.CSharp.SyntaxFacts.IsValidIdentifier)
            ? string.Join(".", parts.Select(part =>
                Microsoft.CodeAnalysis.CSharp.SyntaxFacts.GetKeywordKind(part) == Microsoft.CodeAnalysis.CSharp.SyntaxKind.None ? part : "@" + part))
            : null;
    }
}
