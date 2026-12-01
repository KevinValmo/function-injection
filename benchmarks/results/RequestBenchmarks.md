```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26340.10032)
AMD Ryzen 7 7800X3D 4.19GHz, 1 CPU, 16 logical and 8 physical cores
Memory: 31.11 GB Total, 5.06 GB Available
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4


```
| Method    | Behaviors | Mean      | Error    | StdDev   | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|---------- |---------- |----------:|---------:|---------:|------:|--------:|-------:|----------:|------------:|
| **Interface** | **False**     |  **90.97 ns** | **1.257 ns** | **1.115 ns** |  **1.00** |    **0.00** | **0.0072** |     **360 B** |        **1.00** |
| Function  | False     | 110.34 ns | 1.413 ns | 1.321 ns |  1.21 |    0.02 | 0.0082 |     416 B |        1.16 |
| MediatR   | False     | 130.68 ns | 2.611 ns | 2.180 ns |  1.44 |    0.03 | 0.0100 |     512 B |        1.42 |
| Mediator  | False     | 154.75 ns | 1.580 ns | 1.320 ns |  1.70 |    0.02 | 0.0095 |     480 B |        1.33 |
|           |           |           |          |          |       |         |        |           |             |
| **Interface** | **True**      | **131.87 ns** | **2.323 ns** | **2.173 ns** |  **1.00** |    **0.00** | **0.0076** |     **392 B** |        **1.00** |
| Function  | True      | 161.56 ns | 1.756 ns | 1.466 ns |  1.23 |    0.02 | 0.0157 |     800 B |        2.04 |
| MediatR   | True      | 164.95 ns | 2.060 ns | 1.720 ns |  1.25 |    0.02 | 0.0148 |     744 B |        1.90 |
| Mediator  | True      | 247.91 ns | 3.106 ns | 2.594 ns |  1.88 |    0.04 | 0.0196 |     984 B |        2.51 |
