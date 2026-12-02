using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>A list of flat objects mapped to a new list, as an API returns a page of results.</summary>
[MemoryDiagnoser]
public class ListBenchmarks
{
    private List<Person> people = null!;

    [Params(20, 500)]
    public int Count { get; set; }

    [GlobalSetup]
    public void Setup() => people = TestData.People(Count);

    [Benchmark(Baseline = true)]
    public List<PersonDto> Manual() => ManualMapper.Map(people);

    [Benchmark]
    public List<PersonDto> Select() => people.Select(person => person.ToPersonDto()).ToList();

    [Benchmark]
    public List<PersonDto> Castaway() => people.ToPersonDtoList();

    [Benchmark]
    public List<PersonDto> Mapperly() => MapperlyMapper.Map(people);

    [Benchmark]
    public List<PersonDto> Mapster() => people.Adapt<List<PersonDto>>(MapsterConfig.Instance);
}
