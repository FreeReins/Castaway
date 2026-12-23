using BenchmarkDotNet.Attributes;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>The flat object mapped to a positional record with ten parameters.</summary>
[MemoryDiagnoser]
public class RecordFlatBenchmarks
{
    private readonly Person person = TestData.Person();

    [Benchmark(Baseline = true)]
    public PersonRecord Manual() => ManualMapper.MapRecord(person);

    [Benchmark]
    public PersonRecord Castaway() => person.ToPersonRecord();

    [Benchmark]
    public PersonRecord Mapperly() => MapperlyMapper.MapRecord(person);

    [Benchmark]
    public PersonRecord Mapster() => person.Adapt<PersonRecord>(MapsterConfig.Instance);
}
