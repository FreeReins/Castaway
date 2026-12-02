using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>The order mapped to positional records: a nested record, a list of records and a list of tags.</summary>
[MemoryDiagnoser]
public class RecordNestedBenchmarks
{
    private Order order = null!;

    [Params(1, 20, 500)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup() => order = TestData.Order(Lines);

    [Benchmark(Baseline = true)]
    public OrderRecord Manual() => ManualMapper.MapRecord(order);

    [Benchmark]
    public OrderRecord Castaway() => order.ToOrderRecord();

    [Benchmark]
    public OrderRecord Mapperly() => MapperlyMapper.MapRecord(order);

    [Benchmark]
    public OrderRecord Mapster() => order.Adapt<OrderRecord>(MapsterConfig.Instance);
}
