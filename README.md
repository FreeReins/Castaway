# Castaway

[![NuGet](https://img.shields.io/nuget/v/Castaway?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Castaway)
[![Release](https://github.com/FreeReins/Castaway/actions/workflows/release.yml/badge.svg)](https://github.com/FreeReins/Castaway/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/FreeReins/Castaway/blob/main/LICENSE)

Castaway writes your object-mapping code for you, at compile time. Put `[MapsTo(typeof(Target))]` on a class and
the compiler gets plain extension methods that copy every property both ways. There's no reflection, no run-time
configuration and no run-time dependency. A property with no match is a build error, not a silent gap.

The generated code is ordinary C# that you can read and step through. It's as fast as code written by hand,
because it's the same code you'd write by hand (see [Performance](#performance)).

## Install

```sh
dotnet add package Castaway
```

This adds the latest version. The package is a development dependency: it runs in the compiler and isn't copied to
your output.

It works in any project built with the .NET 8 SDK or later (Visual Studio 17.8+), **whatever the project
targets**: .NET 5 to 10, .NET Framework, netstandard2.0 or 2.1. The generated code is C# 7.3, and newer
features are used only where your project has them: nullable annotations from C# 8, and span-based list filling on
.NET 8+.

## Quick start

```csharp
using Castaway;

[MapsTo(typeof(Product))]
public class ProductEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<ReviewEntity> Reviews { get; set; } = [];
}

var product = entity.ToProduct();        // ProductEntity -> Product
var back = product.ToProductEntity();    // Product -> ProductEntity
```

Castaway writes a static class `ProductEntityMapping` beside `ProductEntity`. It's public if both types are public,
and internal otherwise. `ReviewEntity` needs its own `[MapsTo]`, and the generated code calls it for each review.
[samples/](https://github.com/FreeReins/Castaway/tree/main/samples) has a complete example.

## Features

| Feature | How |
|---|---|
| Method names | `To<Target>()` and `To<Source>()` by default. Per type: `[MapsTo(typeof(T), ToMethod = "ToContract", FromMethod = "ToEntity")]`. For the whole assembly: `[assembly: MapperDefaults(ToMethod = "...", FromMethod = "...")]` |
| One direction only | `[MapsTo(typeof(T), Direction = MapDirection.To)]` (or `MapDirection.From`) |
| Same name, same type | `X = source.X`. Implicit conversions (`int` to `long`, a class to its base) work too |
| Collections of plain values | Copied, never shared. Reads any `IEnumerable<T>`; writes `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` |
| Nested mapped types | A property whose type has its own `[MapsTo]` calls that type's method: single values, collections, nullable or not |
| Different name | `[MapFrom(nameof(Source.Other))]` on either property |
| Skip | `[MapIgnore]` on either property |
| Custom conversion | `[MapWith(typeof(Converters), nameof(Read), nameof(Write))]` on either property. `Read` converts from the class with `[MapsTo]` to its target, and `Write` converts back. Both are static methods, checked at compile time |
| Init-only and `required` properties | Supported: the generated code uses object initializers |
| Inherited properties | Included |

The attributes are written into your project by the generator. If two projects that share internals both use
Castaway, define `CASTAWAY_NO_ATTRIBUTES` in one of them.

## Diagnostics

Every problem is a build error with a message that says what to do.

| Id | When |
|---|---|
| CAST001 | A settable property has no match on the other type. Add it there, or mark it `[MapIgnore]` |
| CAST002 | `[MapFrom]` names a property that doesn't exist |
| CAST003 | A `[MapWith]` method is missing, isn't static, or has the wrong parameter or return type |
| CAST004 | A value that can be null would go into a property that can't hold null |
| CAST005 | Two properties have different types and there's no mapping between them |
| CAST006 | A mapped type is private or protected |
| CAST007 | A type mapped to has no accessible parameterless constructor, or is abstract |
| CAST008 | A mapped type is generic |
| CAST009 | `[MapWith]` gives no method for the way back on a two-way mapping |
| CAST010 | Two mappings would make methods with the same name and parameter |
| CAST011 | Both properties of a pair have `[MapWith]` |
| CAST012 | Two types would get a mapping class with the same name (a nested `Outer.Inner` and a type `OuterInner`) |

## Seeing the generated code

Go To Definition on a mapping method opens the generated file. To keep the files on disk (to read in review or
diff after an upgrade), add this to the project file:

```xml
<PropertyGroup>
  <EmitCompilerGeneratedFiles>true</EmitCompilerGeneratedFiles>
  <CompilerGeneratedFilesOutputPath>Generated</CompilerGeneratedFilesOutputPath>
</PropertyGroup>
<ItemGroup>
  <Compile Remove="Generated/**" />
</ItemGroup>
```

Each class with `[MapsTo]` gets its own file. The generator rewrites a file only when that class, or a mapping it
calls, changes, so it stays out of the way of the editor in large projects.

## Performance

Castaway writes concrete, non-generic code. Every property is a direct assignment, every nested type is a direct
static call, and every collection is a loop over a known count. Nothing runs through reflection, delegates,
dictionaries or generic dispatch, so there's nothing to warm up. On .NET 8 and later, lists are filled through
`CollectionsMarshal` spans.

Measured with BenchmarkDotNet 0.15.8 on .NET 10, AMD Ryzen 9 5900X, Linux. Mean time per mapping (lower is better);
every mapper allocates the same memory. "Nested" is an order with a customer, N lines and a list of three tags, and
every mapper copies the lists rather than sharing them (Mapperly with `UseDeepCloning`).

| Scenario | Hand-written | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|
| Flat, 10 properties | **11.3 ns** | 11.9 ns | 11.8 ns | 20.9 ns |
| Nested, 1 line | **61.3 ns** | 65.2 ns | 68.3 ns | 81.6 ns |
| Nested, 20 lines | 213.7 ns | **203.5 ns** | 212.0 ns | 232.0 ns |
| Nested, 500 lines | 4,121 ns | **3,673 ns** | 4,145 ns | 4,080 ns |

For a flat object, Castaway is the same code you'd write by hand. For lists it's about 5% faster than the usual
hand-written loop at 20 items and 11% faster at 500, because it fills the new list through a span instead of
calling `Add` for each item. For a one-item list that setup costs a few nanoseconds.

Collections read through an interface (`IEnumerable<T>`, `IReadOnlyList<T>` and the like) usually hold a list or
an array underneath. Castaway checks for those and reads them directly, sizes the result from the count when it's
known (including `Enumerable.TryGetNonEnumeratedCount` on .NET 6+), creates sets at their final size where the
framework allows it, and returns the shared `Array.Empty<T>()` for an empty array. "Shapes" maps an
`IEnumerable<T>` to an array, an `IReadOnlyList<T>` to a list, a list to a set, and an empty list, compared with
the loops most people write by hand:

| Shapes | Hand-written | Castaway | Allocated (hand-written / Castaway) |
|---|---:|---:|---:|
| 20 items each | 1,171 ns | **957 ns** | 4.52 KB / **3.91 KB** |
| 500 items each | 24,173 ns | **23,044 ns** | 96.84 KB / **88.63 KB** |

AutoMapper isn't in the comparison: from version 15 it's commercially licensed, and every earlier (MIT-licensed)
version has open security advisories.

Run them yourself:

```sh
dotnet run -c Release --project benchmarks/Castaway.Benchmarks -- --filter '*'
```

## Not yet

- Positional records and constructor mapping (targets need a parameterless constructor)
- Flattening (`Customer.Name` to `CustomerName`) and unflattening
- Generic types
- Dictionaries (they're assigned as they are, not copied)
- Mapping into an existing object, and top-level collection methods (`List<A>` to `List<B>`)
- Converters that take the parent object, and async conversions
- Run-time configuration (by design: everything is decided at compile time)
- Object graphs with cycles

## Versions

Castaway follows [semantic versioning](https://semver.org). Versions aren't written in the code: every merge to
`main` that fixes or adds something is released to NuGet straight away, and its version comes from the commit
messages (a fix is a patch, a feature is a minor version, a breaking change is a major one). While the version is
below 1.0, a breaking change raises the minor version.

What changed in each version is in the [releases](https://github.com/FreeReins/Castaway/releases), and the generated code says which version wrote it
in its `[GeneratedCode]` attribute.

## Contributing

See [CONTRIBUTING.md](https://github.com/FreeReins/Castaway/blob/main/CONTRIBUTING.md). Run `scripts/check.sh` before opening a pull request.

## Support the project

If Castaway saves you time, you can [buy me a coffee](https://buymeacoffee.com/strifer.btw).

## License

[MIT](https://github.com/FreeReins/Castaway/blob/main/LICENSE)
