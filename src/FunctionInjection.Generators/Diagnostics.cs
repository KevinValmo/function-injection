using Microsoft.CodeAnalysis;

namespace FunctionInjection.Generators;

internal static class Diagnostics
{
    private const string Category = "FunctionInjection";

    // Where the IDE sends whoever clicks the id of an error: the table of the README that lists them.
    private const string HelpLink = "https://github.com/KevinValmo/function-injection#diagnostics";

    public static readonly DiagnosticDescriptor NotStatic = Error(
        "FI001",
        "A function factory must be static",
        "'{0}' is marked with [Function] but is not static: the generated registration cannot call it");

    public static readonly DiagnosticDescriptor NotADelegate = Error(
        "FI002",
        "A function factory must return a delegate",
        "'{0}' is marked with [Function] but returns '{1}', which is not a delegate type");

    public static readonly DiagnosticDescriptor NotAccessible = Error(
        "FI003",
        "A function factory must be accessible",
        "'{0}' is marked with [Function] but the generated registration cannot reach it: the method and the types that contain it must be public or internal, and not generic");

    public static readonly DiagnosticDescriptor ByReferenceParameter = Error(
        "FI004",
        "A function factory cannot take parameters by reference",
        "The parameter '{1}' of '{0}' is passed by reference: a dependency is resolved from the container and passed by value");

    public static readonly DiagnosticDescriptor TypeArguments = Error(
        "FI005",
        "A generic function factory needs its type arguments",
        "'{0}' has {1} type parameter(s) but this [Function] gives {2}: write one typeof for each, as in [Function(typeof(Order))]");

    public static readonly DiagnosticDescriptor DuplicateFunction = Error(
        "FI006",
        "A delegate type can be registered once",
        "The function '{0}' is registered more than once: '{1}' also returns it");

    public static readonly DiagnosticDescriptor DuplicateName = Error(
        "FI007",
        "Function names must be unique",
        "The function name '{0}' is used by more than one function: '{1}' and '{2}'. Give one of them another name with [FunctionMetadata(Name = ...)].");

    public static readonly DiagnosticDescriptor RegistrationMethodShape = Error(
        "FI008",
        "A registration method must be a static partial method that takes an IServiceCollection",
        "'{0}' is marked with [FunctionRegistrations] but {1}: write it as 'static partial IServiceCollection Name(this IServiceCollection services);' in a class that is not generic or nested");

    public static readonly DiagnosticDescriptor DuplicateRegistrationMethod = Error(
        "FI009",
        "A project has one registration method",
        "'{0}' is marked with [FunctionRegistrations] but '{1}' already registers the functions of this project");

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, Category, DiagnosticSeverity.Error, isEnabledByDefault: true, helpLinkUri: HelpLink);
}
