using BenchmarkDotNet.Running;
using Castaway.Benchmarks;

// Checks that every mapper gives the same answer before timing any of them, then runs what the arguments select:
//   dotnet run -c Release --project benchmarks/Castaway.Benchmarks -- --filter '*'
//   dotnet run -c Release --project benchmarks/Castaway.Benchmarks -- --filter '*Nested*' --job short
MapperCheck.Run();
BenchmarkSwitcher.FromAssembly(typeof(MapperCheck).Assembly).Run(args);
