using BenchmarkDotNet.Running;

// dotnet run -c Release --project benchmarks/FunctionInjection.Benchmarks -- --filter *
BenchmarkSwitcher.FromAssembly(typeof(Program).Assembly).Run(args);
