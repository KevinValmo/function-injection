; Shipped analyzer releases
; https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.Analyzers/ReleaseTrackingAnalyzers.Help.md

## Release 0.1.0

### New Rules

Rule ID | Category | Severity | Notes
--------|----------|----------|-------
FI001 | FunctionInjection | Error | A function factory must be static
FI002 | FunctionInjection | Error | A function factory must return a delegate
FI003 | FunctionInjection | Error | A function factory must be accessible
FI004 | FunctionInjection | Error | A function factory cannot take parameters by reference
FI005 | FunctionInjection | Error | A generic function factory needs its type arguments
FI006 | FunctionInjection | Error | A delegate type can be registered once
FI007 | FunctionInjection | Error | Function names must be unique
FI008 | FunctionInjection | Error | A registration method must be a static partial method that takes an IServiceCollection
FI009 | FunctionInjection | Error | A project has one registration method
