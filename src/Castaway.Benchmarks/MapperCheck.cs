using System.Text.Json;
using Castaway.Benchmarks.Mappers;
using Castaway.Benchmarks.Models;
using Mapster;

namespace Castaway.Benchmarks;

/// <summary>
/// Fails fast when a mapper's output differs from the hand-written one, or shares a list with its source, so no
/// benchmark times code that does less work.
/// </summary>
public static class MapperCheck
{
    private static readonly string[] Names = ["Castaway", "Mapperly", "Mapster"];

    public static void Run()
    {
        var person = TestData.Person();
        Same("flat", ManualMapper.Map(person), person.ToPersonDto(), MapperlyMapper.Map(person), person.Adapt<PersonDto>(MapsterConfig.Instance));

        var people = TestData.People();
        Same("list", ManualMapper.Map(people), people.ToPersonDtoList(), MapperlyMapper.Map(people), people.Adapt<List<PersonDto>>(MapsterConfig.Instance));

        var order = TestData.Order();
        OrderDto[] orders = [order.ToOrderDto(), MapperlyMapper.Map(order), order.Adapt<OrderDto>(MapsterConfig.Instance)];
        Same("nested", ManualMapper.Map(order), orders);
        for (var i = 0; i < orders.Length; i++)
        {
            if (ReferenceEquals(orders[i].Tags, order.Tags))
            {
                throw new InvalidOperationException($"{Names[i]} shares the tags list with its source instead of copying it.");
            }
        }

        Same("flat record", ManualMapper.MapRecord(person), person.ToPersonRecord(), MapperlyMapper.MapRecord(person), person.Adapt<PersonRecord>(MapsterConfig.Instance));

        OrderRecord[] records = [order.ToOrderRecord(), MapperlyMapper.MapRecord(order), order.Adapt<OrderRecord>(MapsterConfig.Instance)];
        Same("nested record", ManualMapper.MapRecord(order), records);
        for (var i = 0; i < records.Length; i++)
        {
            if (ReferenceEquals(records[i].Tags, order.Tags))
            {
                throw new InvalidOperationException($"{Names[i]} shares the tags list with its source record instead of copying it.");
            }
        }

        var basket = TestData.Basket();
        SameAsManual("shapes", ManualMapper.Map(basket), basket.ToBasket());
    }

    private static void SameAsManual<T>(string scenario, T expected, T actual)
    {
        if (JsonSerializer.Serialize(actual) != JsonSerializer.Serialize(expected))
        {
            throw new InvalidOperationException($"Castaway maps the {scenario} case differently from the hand-written mapper.");
        }
    }

    private static void Same<T>(string scenario, T expected, params T[] actual)
    {
        var want = JsonSerializer.Serialize(expected);
        for (var i = 0; i < actual.Length; i++)
        {
            if (JsonSerializer.Serialize(actual[i]) != want)
            {
                throw new InvalidOperationException($"{Names[i]} maps the {scenario} case differently from the hand-written mapper.");
            }
        }
    }
}
