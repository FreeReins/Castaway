using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>One flat object with ten properties.</summary>
[MemoryDiagnoser]
public class FlatBenchmarks
{
    private readonly Person person = TestData.Person();

    [Benchmark(Baseline = true)]
    public PersonDto Manual() => ManualMapper.Map(person);

    [Benchmark]
    public PersonDto Castaway() => person.ToPersonDto();

    [Benchmark]
    public PersonDto Mapperly() => MapperlyMapper.Map(person);

    [Benchmark]
    public PersonDto Mapster() => person.Adapt<PersonDto>(MapsterConfig.Instance);
}
