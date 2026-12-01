```

BenchmarkDotNet v0.16.0-preview.2, Windows 11 (10.0.26340.10032)
AMD Ryzen 7 7800X3D 4.19GHz, 1 CPU, 16 logical and 8 physical cores
Memory: 31.11 GB Total, 5.06 GB Available
.NET SDK 11.0.100
  [Host]     : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4
  DefaultJob : .NET 11.0.0 (11.0.0, 11.0.26.53018), X64 RyuJIT x86-64-v4


```
| Method    | Behaviors | Mean       | Error     | StdDev    | Ratio | RatioSD | Gen0   | Allocated | Alloc Ratio |
|---------- |---------- |-----------:|----------:|----------:|------:|--------:|-------:|----------:|------------:|
| **Interface** | **False**     |   **2.509 ns** | **0.0205 ns** | **0.0160 ns** |  **1.00** |    **0.00** |      **-** |         **-** |          **NA** |
| Function  | False     |   2.596 ns | 0.0345 ns | 0.0305 ns |  1.03 |    0.01 |      - |         - |          NA |
| MediatR   | False     |  69.568 ns | 0.9923 ns | 0.8796 ns | 27.72 |    0.38 | 0.0029 |     144 B |          NA |
| Mediator  | False     |  48.969 ns | 0.4058 ns | 0.3389 ns | 19.51 |    0.18 | 0.0016 |      80 B |          NA |
|           |           |            |           |           |       |         |        |           |             |
| **Interface** | **True**      |   **2.819 ns** | **0.0350 ns** | **0.0293 ns** |  **1.00** |    **0.00** |      **-** |         **-** |          **NA** |
| Function  | True      |  21.756 ns | 0.2934 ns | 0.2745 ns |  7.72 |    0.12 | 0.0040 |     200 B |          NA |
| MediatR   | True      | 103.279 ns | 1.7119 ns | 1.6013 ns | 36.64 |    0.66 | 0.0075 |     376 B |          NA |
| Mediator  | True      |  74.222 ns | 0.9811 ns | 0.9178 ns | 26.33 |    0.41 | 0.0033 |     168 B |          NA |
