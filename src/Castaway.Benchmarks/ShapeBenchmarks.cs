using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;

namespace Castaway.Benchmarks;

/// <summary>Collections read through interfaces, built as a set, or empty.</summary>
[MemoryDiagnoser]
public class ShapeBenchmarks
{
    private BasketEntity basket = null!;

    [Params(20, 500)]
    public int Lines { get; set; }

    [GlobalSetup]
    public void Setup() => basket = TestData.Basket(Lines);

    [Benchmark(Baseline = true)]
    public Basket Manual() => ManualMapper.Map(basket);

    [Benchmark]
    public Basket Castaway() => basket.ToBasket();
}
