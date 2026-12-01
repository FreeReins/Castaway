using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>An order with a nested customer, a list of lines and a list of tags.</summary>
[MemoryDiagnoser]
public class NestedBenchmarks
{
    private Order order = null!;

    [Params(1, 20, 500)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup() => order = TestData.Order(Lines);

    [Benchmark(Baseline = true)]
    public OrderDto Manual() => ManualMapper.Map(order);

    [Benchmark]
    public OrderDto Castaway() => order.ToOrderDto();

    [Benchmark]
    public OrderDto Mapperly() => MapperlyMapper.Map(order);

    [Benchmark]
    public OrderDto Mapster() => order.Adapt<OrderDto>(MapsterConfig.Instance);
}
