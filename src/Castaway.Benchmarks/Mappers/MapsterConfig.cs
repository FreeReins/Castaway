using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks.Mappers;

/// <summary>
/// Mapster, configured and compiled once before any benchmark runs. AutoMapper isn't compared: from 15.0 it's
/// commercially licensed, and every earlier (MIT) version has open security advisories.
/// </summary>
public static class MapsterConfig
{
    public static readonly TypeAdapterConfig Instance = Create();

    private static TypeAdapterConfig Create()
    {
        var config = new TypeAdapterConfig();
        config.NewConfig<Person, PersonDto>();
        config.NewConfig<List<Person>, List<PersonDto>>();
        config.NewConfig<Order, OrderDto>();
        config.NewConfig<Person, PersonRecord>();
        config.NewConfig<Order, OrderRecord>();
        config.Compile();
        return config;
    }
}
