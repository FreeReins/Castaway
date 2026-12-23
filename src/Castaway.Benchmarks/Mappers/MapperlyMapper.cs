using Castaway.Benchmarks.Models;
using Riok.Mapperly.Abstractions;

namespace Castaway.Benchmarks.Mappers;

/// <summary>
/// Mapperly needs a partial class; that's its design, not ours. Deep cloning makes it copy lists of the same type,
/// as Castaway and the hand-written mapper do, instead of sharing them with the source.
/// </summary>
[Mapper(UseDeepCloning = true)]
public static partial class MapperlyMapper
{
    public static partial PersonDto Map(Person source);

    public static partial List<PersonDto> Map(List<Person> source);

    public static partial OrderDto Map(Order source);

    public static partial PersonRecord MapRecord(Person source);

    public static partial OrderRecord MapRecord(Order source);
}
