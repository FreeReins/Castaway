# Castaway: compile-time object mapper for C# and .NET

[![NuGet](https://img.shields.io/nuget/v/Castaway?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Castaway)
[![Downloads](https://img.shields.io/nuget/dt/Castaway?logo=nuget&label=Downloads)](https://www.nuget.org/packages/Castaway)
[![Release](https://github.com/FreeReins/Castaway/actions/workflows/release.yml/badge.svg)](https://github.com/FreeReins/Castaway/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/FreeReins/Castaway/blob/main/LICENSE)

**Castaway is a fast, reflection-free object mapper for C#, built as a Roslyn source generator.** Add one attribute
and your entities, DTOs, view models and API contracts get mapping methods in both directions, written at compile
time as plain C#. There's no reflection, no run-time configuration and no run-time dependency. If you forget a
property, the build fails, so mapping bugs don't make it to production.

```csharp
[MapsTo(typeof(ProductDto))]
public class Product { /* ... */ }

var dto = product.ToProductDto();   // generated at compile time
var back = dto.ToProduct();         // and the way back, for free
```

- ⚡ **As fast as hand-written code**, and [faster on lists](#performance): it beats Mapperly, Mapster and the
  usual hand-written loop on 20- and 500-item collections.
- 🛡️ **Mapping mistakes are build errors.** A property with no match is error
  [CAST001](#diagnostics), not a silent `null` you find in production.
- 🔍 **Code you can read.** Go To Definition takes you to ordinary C#. Set breakpoints in it, step through it and
  review it in a diff.
- 📦 **Nothing ships with your app.** It's a development-only package with no run-time assembly and no
  dependencies. With no reflection, there's nothing for trimming or Native AOT to break.
- 🎯 **Runs on every project.** Your project can target .NET 5 to 10, .NET Framework, or netstandard2.0 and 2.1.
- 🆓 **MIT-licensed.** If you're moving off AutoMapper after its license change, Castaway is a free, compile-time
  alternative.

## Install

```sh
dotnet add package Castaway
```

This adds the latest version. Castaway is a development dependency: it runs in the compiler and isn't copied to
your build output.

It works in any project built with the .NET 8 SDK or later (Visual Studio 17.8+), **whatever the project
targets**: .NET 5 to 10, .NET Framework, netstandard2.0 or 2.1. The generated code is C# 7.3, and newer
features are used only where your project has them: nullable annotations from C# 8, and span-based list filling on
.NET 8+.

## Quick start

Put `[MapsTo]` on one of the two classes:

```csharp
using Castaway;

[MapsTo(typeof(Product))]
public class ProductEntity
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<ReviewEntity> Reviews { get; set; } = [];
}

public class Product
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<Review> Reviews { get; set; } = [];
}
```

Then call the generated extension methods:

```csharp
var product = entity.ToProduct();        // ProductEntity -> Product
var back = product.ToProductEntity();    // Product -> ProductEntity
```

That's all. `ReviewEntity` gets its own `[MapsTo(typeof(Review))]`, and the generated code calls it for each
review. [samples/](https://github.com/FreeReins/Castaway/tree/main/samples) has a complete, runnable example.

### What it writes

Castaway writes a static class `ProductEntityMapping` beside `ProductEntity`. It's public if both types are public,
and internal otherwise. Here it is, trimmed for reading:

```csharp
public static class ProductEntityMapping
{
    public static Product ToProduct(this ProductEntity source)
    {
        return new Product
        {
            Id = source.Id,
            Name = source.Name,
            Reviews = MapCollection1(source.Reviews), // a sized loop calling ReviewEntityMapping.ToReview
        };
    }

    public static ProductEntity ToProductEntity(this Product source) { /* the same, the other way */ }
}
```

It's the code you'd write by hand, but you don't have to keep it in sync. Add a property to `Product` and forget
it on `ProductEntity`, and the build stops:

```text
error CAST001: Product.Sku has no match on ProductEntity. Add it there, or mark it [MapIgnore].
```

## Features

| Feature | How |
|---|---|
| Method names | `To<Target>()` and `To<Source>()` by default. Per type: `[MapsTo(typeof(T), ToMethod = "ToContract", FromMethod = "ToEntity")]`. For the whole assembly: `[assembly: MapperDefaults(ToMethod = "...", FromMethod = "...")]` |
| One direction only | `[MapsTo(typeof(T), Direction = MapDirection.To)]` (or `MapDirection.From`) |
| Same name, same type | `X = source.X`. Implicit conversions (`int` to `long`, a class to its base) work too |
| Collections of plain values | Copied, never shared. Reads any `IEnumerable<T>`; writes `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` |
| Nested mapped types | A property whose type has its own `[MapsTo]` calls that type's method: single values, collections, nullable or not |
| Different name | `[MapFrom(nameof(Source.Other))]` on either property |
| Flattening | `CustomerName = source.Customer.Name`, and `CustomerAddressCity` from `Customer.Address.City`, for a property no other property matches. If `Customer` can be null, so must `CustomerName`, which then gets null. It works on either type, one way: the way back would need unflattening, so a two-way mapping needs a `Customer` to map back from, or `Direction` ([CAST015](#diagnostics)) |
| Skip | `[MapIgnore]` on either property. On `Customer`, it also stops `CustomerName` being flattened from it |
| Custom conversion | `[MapWith(typeof(Converters), nameof(Read), nameof(Write))]` on either property. `Read` converts from the class with `[MapsTo]` to its target, and `Write` converts back. Both are static methods, checked at compile time |
| Init-only and `required` properties | Supported: the generated code uses object initializers |
| Constructors and positional records | A type with no parameterless constructor is created through the constructor with the most parameters. Each parameter takes the property with the same name, ignoring case (`id` gets `Id`), so `record ProductDto(int Id, string Name)` works, as do `[property: MapFrom]` and `[MapWith]`. Properties the constructor doesn't set go in an object initializer |
| Inherited properties | Included |
| Nullable reference types | Checked: a value that can be null won't go into a property that can't hold it ([CAST004](#diagnostics)) |

The generator writes the attributes into your project. If two projects that share internals both use Castaway,
define `CASTAWAY_NO_ATTRIBUTES` in one of them.

## Performance

Castaway writes concrete, non-generic code. Every property is a direct assignment, every nested type is a direct
static call, and every collection is a loop over a known count. Nothing runs through reflection, delegates,
dictionaries or generic dispatch, so there's no startup cost and nothing to warm up. On .NET 8 and later, lists are
filled through `CollectionsMarshal` spans.

Measured with BenchmarkDotNet 0.15.8 on .NET 10, AMD Ryzen 9 5900X, Linux. Mean time per mapping (lower is better);
every mapper allocates the same memory. "Nested" is an order with a customer, N lines and a list of three tags, and
every mapper copies the lists rather than sharing them (Mapperly with `UseDeepCloning`).

| Scenario | Hand-written | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|
| Flat, 10 properties | **11.3 ns** | 11.4 ns | 11.7 ns | 21.3 ns |
| Nested, 1 line | **59.8 ns** | 67.0 ns | 69.7 ns | 82.6 ns |
| Nested, 20 lines | 222.8 ns | **210.6 ns** | 217.5 ns | 235.9 ns |
| Nested, 500 lines | 3,974 ns | **3,698 ns** | 4,148 ns | 4,137 ns |

For a flat object, Castaway is the same code you'd write by hand. For lists it's about 5% faster than the usual
hand-written loop at 20 items and 7% faster at 500, because it fills the new list through a span instead of
calling `Add` for each item. For a one-item list that setup costs a few nanoseconds.

The same objects mapped to positional records (`record PersonRecord(int Id, ...)`, and an order record with a
customer record and a list of line records) go through each record's constructor:

| Records | Hand-written | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|
| Flat, 10 parameters | 10.5 ns | 10.5 ns | **10.4 ns** | 27.4 ns |
| Nested, 1 line | **47.1 ns** | 47.7 ns | 49.0 ns | 83.9 ns |
| Nested, 20 lines | 234.5 ns | **199.0 ns** | 207.6 ns | 381.8 ns |
| Nested, 500 lines | 4,391 ns | **3,983 ns** | 4,210 ns | 8,140 ns |

A flat record is a tie between the generators and hand-written code: the differences are within the measurement
error. With lists, Castaway is 15% faster than the hand-written loop at 20 items and 9% faster at 500.

Collections read through an interface (`IEnumerable<T>`, `IReadOnlyList<T>` and the like) usually hold a list or
an array underneath. Castaway checks for those and reads them directly, sizes the result from the count when it's
known (including `Enumerable.TryGetNonEnumeratedCount` on .NET 6+), creates sets at their final size where the
framework allows it, and returns the shared `Array.Empty<T>()` for an empty array. "Shapes" maps an
`IEnumerable<T>` to an array, an `IReadOnlyList<T>` to a list, a list to a set, and an empty list, compared with
the loops most people write by hand:

| Shapes | Hand-written | Castaway | Allocated (hand-written / Castaway) |
|---|---:|---:|---:|
| 20 items each | 1,115 ns | **948 ns** | 4.52 KB / **3.91 KB** |
| 500 items each | 24,703 ns | **22,422 ns** | 96.84 KB / **88.63 KB** |

AutoMapper isn't in the comparison: from version 15 it's commercially licensed, and every earlier (MIT-licensed)
version has open security advisories.

Run them yourself:

```sh
dotnet run -c Release --project benchmarks/Castaway.Benchmarks -- --filter '*'
```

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
| CAST007 | A type mapped to has no accessible constructor, or is abstract |
| CAST008 | A mapped type is generic |
| CAST009 | `[MapWith]` gives no method for the way back on a two-way mapping |
| CAST010 | Two mappings would make methods with the same name and parameter |
| CAST011 | Both properties of a pair have `[MapWith]` |
| CAST012 | Two types would get a mapping class with the same name (a nested `Outer.Inner` and a type `OuterInner`) |
| CAST013 | A type mapped to has no parameterless constructor, and more than one with the most parameters |
| CAST014 | A constructor parameter has no matching property on the other type, or its property is `[MapIgnore]` |
| CAST015 | A property is only read by flattening, and the way back, which can't unflatten it, would leave it unset |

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

Each class with `[MapsTo]` gets its own file. The generator is incremental: it rewrites a file only when that
class, or a mapping it calls, changes, so it stays out of the way of the editor in large solutions.

## FAQ

**Is Castaway an alternative to AutoMapper?**
Yes. It covers the common case, copying properties between entities, DTOs and view models, with code written at
compile time instead of reflection at run time. It's MIT-licensed, and a missing property is a build error rather
than something `AssertConfigurationIsValid` has to find at run time.

**How is it different from Mapperly?**
Both are source generators. Castaway maps both ways from one attribute on the class itself, with no mapper class to
declare, and treats every unmatched property as an error by default. It's also faster on collections (see the
[benchmarks](#performance)).

**Does it work with Native AOT and trimming?**
The generated code is plain property assignments and loops, with no reflection, so there's nothing for the trimmer
to remove or for AOT to fail on.

**Does it work with Entity Framework Core, ASP.NET Core, Blazor or MAUI?**
Yes. Castaway maps plain C# classes, so it works anywhere they do. It doesn't generate `IQueryable` projections.

## Roadmap

These aren't supported yet, most useful first:

- Top-level collection methods (`List<A>` to `List<B>`), so a list needs no `Select(x => x.ToB()).ToList()`
- Mapping into an existing object, for updating a tracked entity from a request
- Unflattening (`CustomerName` back to `Customer.Name`), so flattening works both ways
- Flattening paths named in `[MapFrom]` (`Customer.Name`), for names that don't spell the path
- Dictionaries (they're assigned as they are, not copied)
- Generic types
- Converters that take the parent object, and async conversions
- Object graphs with cycles

Run-time configuration is left out on purpose: everything is decided at compile time.

Need one of these? [Open an issue](https://github.com/FreeReins/Castaway/issues). Hearing what people use helps
decide what comes next.

## Versions

Castaway follows [semantic versioning](https://semver.org). Every merge to `main` that fixes or adds something is
released to NuGet straight away, and its version comes from the commit messages (a fix is a patch, a feature is a
minor version, a breaking change is a major one).

What changed in each version is in the [releases](https://github.com/FreeReins/Castaway/releases), and the
generated code says which version wrote it in its `[GeneratedCode]` attribute.

## Used by

- [ChefBot](https://github.com/FreeReins/chef-bot), a self-hosted meal planner: every stored entity's mapping to
  its data contract.

## Contributing

Bug reports, feature requests and pull requests are welcome. See
[CONTRIBUTING.md](https://github.com/FreeReins/Castaway/blob/main/CONTRIBUTING.md), and run `scripts/check.sh`
before opening a pull request.

## Support the project

If Castaway saves you time, ⭐ [star the repository](https://github.com/FreeReins/Castaway) so other .NET developers
can find it, or [buy me a coffee](https://buymeacoffee.com/strifer.btw).

## License

[MIT](https://github.com/FreeReins/Castaway/blob/main/LICENSE)
