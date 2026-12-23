# Castaway: compile-time object mapper for C# and .NET

[![NuGet](https://img.shields.io/nuget/v/Castaway?logo=nuget&label=NuGet)](https://www.nuget.org/packages/Castaway)
[![Downloads](https://img.shields.io/nuget/dt/Castaway?logo=nuget&label=Downloads)](https://www.nuget.org/packages/Castaway)
[![Release](https://github.com/FreeReins/Castaway/actions/workflows/release.yml/badge.svg)](https://github.com/FreeReins/Castaway/actions/workflows/release.yml)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue)](https://github.com/FreeReins/Castaway/blob/main/LICENSE)

Castaway is a fast, reflection-free object mapper for C#, built as a Roslyn source generator. Add one attribute
and your entities, DTOs, view models and API contracts get mapping methods in both directions, written at compile
time as plain C#. There's no reflection, no run-time configuration and no run-time dependency. If you forget a
property, the build fails, so mapping bugs don't make it to production.

```csharp
[MapsTo(typeof(ProductDto))]
public class Product { /* ... */ }

var dto = product.ToProductDto();   // generated at compile time
var back = dto.ToProduct();         // and the way back, for free
var dtos = products.ToProductDtoList();   // and for a whole list
dto.ToProduct(product);             // or update an object you already have
var rows = db.Products.ProjectToProductDto();   // or select in the database query itself
```

- ⚡ **As fast as hand-written code**, and [faster on nested lists](#performance): it beats Mapperly, Mapster and
  the usual hand-written loop on objects holding 20- and 500-item collections.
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

It works in any project built with the .NET 8 SDK or later (Visual Studio 17.8+), whatever the project
targets: .NET 5 to 10, .NET Framework, netstandard2.0 or 2.1. The generated code is C# 7.3, and newer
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
var products = entities.ToProductList(); // any IEnumerable<ProductEntity> -> List<Product>
product.ToProductEntity(entity);         // sets entity's properties from product, in place
var query = db.ProductEntities.ProjectToProduct(); // an IQueryable<Product>: the database reads only what Product needs
```

That's all. `ReviewEntity` gets its own `[MapsTo(typeof(Review))]`, and the generated code calls it for each
review. [src/Castaway.Sample](https://github.com/FreeReins/Castaway/tree/main/src/Castaway.Sample) has a complete, runnable example.

### What it writes

Castaway writes a static class `ProductEntityMapping` beside `ProductEntity`. It's public if both types are public,
and internal otherwise or when you [say so](#features). Here it is, trimmed for reading:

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

    public static void ToProduct(this ProductEntity source, Product destination)
    {
        destination.Id = source.Id;
        destination.Name = source.Name;
        if (destination.Reviews is null)
        {
            destination.Reviews = MapCollection1(source.Reviews);
        }
        else
        {
            UpdateCollection1(source.Reviews, destination.Reviews); // updates the reviews it has, matched by key
        }
    }

    public static ProductEntity ToProductEntity(this Product source) { /* the same, the other way */ }
    public static void ToProductEntity(this Product source, ProductEntity destination) { /* the same */ }

    public static List<Product> ToProductList(this IEnumerable<ProductEntity> source)
    {
        return MapCollection3(source); // reads a list or an array directly, and sizes the result from the count
    }

    public static List<ProductEntity> ToProductEntityList(this IEnumerable<Product> source) { /* the same */ }

    public static IQueryable<Product> ProjectToProduct(this IQueryable<ProductEntity> source)
    {
        return Queryable.Select(source, Projection1);
    }

    private static readonly Expression<Func<ProductEntity, Product>> Projection1 =
        source => new Product
        {
            Id = source.Id,
            Name = source.Name,
            Reviews = Enumerable.ToList(Enumerable.Select(source.Reviews, item1 => new Review { /* ... */ })),
        };

    public static IQueryable<ProductEntity> ProjectToProductEntity(this IQueryable<Product> source) { /* the same */ }
}
```

It's the code you'd write by hand, but you don't have to keep it in sync. Add a property to `Product` and forget
it on `ProductEntity`, and the build stops:

```text
error CAST001: Product.Sku has no match on ProductEntity. Add it there, mark it [MapIgnore], or name it in Ignore on [MapsTo].
```

## Features

| Feature | How |
|---|---|
| Method names | `To<Target>()` and `To<Source>()` by default. Per type: `[MapsTo(typeof(T), ToMethod = "ToContract", FromMethod = "ToEntity")]`. For the whole assembly: `[assembly: MapperDefaults(ToMethod = "...", FromMethod = "...")]` |
| Whole collections | Every method has a `List` version: `entities.ToProductList()` takes any `IEnumerable<ProductEntity>` and returns a new `List<Product>`, in the same order. With custom names, `ToContract` gets `ToContractList` |
| Updating an existing object | Every method has an overload that sets the properties of an object you already have, such as an entity Entity Framework tracks: `request.ToProductEntity(entity)`. It sets every property with a `set` accessor. Properties set only through the constructor or `init` keep their values, and structs and records of `init` properties get no overload. Nested objects are updated in place, so Entity Framework keeps tracking them: see the next row |
| Updating nested objects and collections in place | A nested object the destination already has is updated with its own overload, and created only when it's null. A collection of mapped objects (`List<T>`, `IList<T>`, `ICollection<T>`, `HashSet<T>`, `ISet<T>`) keeps its items: they're matched by key, the way Entity Framework Core finds one (the property with `[Key]`, otherwise `Id` or `<Type>Id`, inherited ones too). A matched item is updated, a new one is added and one the source no longer has is removed, so the context sees exactly what changed. With no key, a list's items are matched by position. Arrays, read-only collections and collections of plain values are replaced |
| `IQueryable` projections | Every method has a `Project` version: `db.Products.ProjectToProductDto()` takes an `IQueryable<Product>` and selects a `ProductDto` inside the query, so Entity Framework Core reads only the columns the DTO needs, and joins what it flattens or nests. The selector is an expression tree written out in full: nested objects are created inline and collections become `Select(...).ToList()`. `[MapWith]` converters are called as they are, which Entity Framework runs on the rows it reads. A type that contains itself (`Node.Children`) gets no projection, since it would have to be written out forever. With custom names, `ToContract` gets `ProjectToContract` |
| Types you don't own | `[assembly: MapsTo(typeof(OrderReply), typeof(Order))]` maps a library's or a generated gRPC client's type, which can't have the attribute, and works with the other settings (`ToMethod`, `Direction`). The class `OrderReplyMapping` is written in `OrderReply`'s namespace, as it would be beside the type, unless the mapping names another (see the next row). Its properties are matched by name. `Ignore`, `Inputs` and `[assembly: MapWith]` (all below) say what the names don't, since `[MapFrom]`, `[MapIgnore]` and the other attributes can only go on your own type's side |
| Internal mappings, and their namespace | The generated class is public when the types it maps are. `Accessibility = MapperAccessibility.Internal` on `[MapsTo]` makes its methods internal, and `[assembly: MapperDefaults(Accessibility = ...)]` does for every mapping that doesn't say. `Namespace = "MyApp.Mapping"` on `[MapsTo]` puts the class in that namespace. With both, two projects can each map the same library type, and a third can reference them both |
| One direction only | `[MapsTo(typeof(T), Direction = MapDirection.To)]` (or `MapDirection.From`) |
| Same name, same type | `X = source.X`. Implicit conversions (`int` to `long`, a class to its base) work too |
| Collections of plain values | Copied, never shared. Reads any `IEnumerable<T>`; writes `T[]`, `List<T>`, `IList<T>`, `ICollection<T>`, `IEnumerable<T>`, `IReadOnlyList<T>`, `IReadOnlyCollection<T>`, `HashSet<T>`, `ISet<T>` |
| Nested mapped types | A property whose type has its own `[MapsTo]` calls that type's method: single values, collections, nullable or not |
| Different name | `[MapFrom(nameof(Source.Other))]` on either property |
| Flattening | `CustomerName = source.Customer.Name`, and `CustomerAddressCity` from `Customer.Address.City`, for a property no other property matches. If `Customer` can be null, so must `CustomerName`, which then gets null. It works on either type |
| Unflattening | The way back from flattening: `Customer = new Customer { Name = source.CustomerName, Address = new Address { City = source.CustomerAddressCity } }`, when no property named `Customer` fills it. Properties the flat type doesn't carry keep the new object's defaults. An update method sets the values on the `Customer` the destination already holds, so an entity keeps the rest, and creates one only when it's null; a struct is replaced. Each object is created with an object initializer, so it needs a constructor without parameters, and a path with a property that can't be set is left out ([CAST015](#diagnostics) when nothing is left) |
| A nested object's property | `[MapFrom("Customer.Name")]` names the path, for a property whose name doesn't spell it, and works both ways as flattening and unflattening do. Several columns with `[MapFrom("Settings.Theme")]` and so on fill one `Settings` object, which an update method keeps. A part of the path that doesn't exist is a build error ([CAST002](#diagnostics)) |
| Order of a collection | `[MapOrderBy(nameof(Line.Position))]` on a collection reads its items in that order, or with `Descending = true` the highest first. It applies when the property is the one read. An update method puts the items of a list in that order too, and projections write `OrderBy`, which Entity Framework Core turns into `ORDER BY` |
| A child's parent key | `[MapFromParent(nameof(Order.Id))]` on `OrderLine.OrderId` fills it from the order whenever the line is mapped as part of one, by create and update methods and projections, as a nested object or in a collection. When `OrderLine` is mapped by itself, the property is left alone, as with `[MapIgnore]`. The parent type needs a property with that name ([CAST025](#diagnostics)). If the mapping doesn't set the parent's property (a key the type makes for itself), there's no projection |
| Skip | `[MapIgnore]` on either property. On `Customer`, it also stops `CustomerName` being flattened from it. `[MapIgnore(Direction = MapDirection.From)]` leaves it out of one direction: on the class with `[MapsTo]`, that reads the property into the target but never writes it back, as for an entity's navigation property |
| Skip, on types you don't own | `[assembly: MapsTo(typeof(User), typeof(UserReply), Ignore = new[] { nameof(User.PasswordHash) })]` leaves out the named properties of either type, as `[MapIgnore]` does. Each name has to match a property ([CAST021](#diagnostics)), so a rename can't quietly stop leaving out a secret, and a new property is still reported until it's mapped or named too |
| Fixed value | `[MapValue("database")]` on a property sets it to that constant whenever its type is created or updated, projections included. Nothing is read from it on the way back, so the other type needs no property for it: a DTO's `Source` can be `"database"` for everything read from a row. The value is a constant of the property's type, or a number such as `1.5` for a `decimal` ([CAST022](#diagnostics)). For a type an attribute can't hold, such as `Guid`, use a `[MapWith]` method (below) |
| Shared objects and cycles | `[MapsTo(typeof(OrderDto), PreserveReferences = true)]` maps each source object once per call, by reference, and uses the result wherever that object turns up: order lines that share a product get one shared `ProductDto`, also across a `List` method and in an update method. Objects that refer to each other map too, as long as the property that closes the cycle has a `set` accessor; one that goes through a constructor parameter, `init` or `required` property throws an `InvalidOperationException` that says so. It covers every mapping reached from this one, whatever their own settings. Keeping track costs a lookup per object, so it's off by default. Projections don't use it: they select a copy each time. An update keeps the object a place already holds, but doesn't look for one held elsewhere: if an earlier place was empty, the object created for it is used from then on. With tracked entities that can mean two objects with one key, so leave a shared navigation property out of the way back with `[MapIgnore(Direction = ...)]` and set its foreign key |
| Enums | Two different enums map by name: each value goes to the member with the same name, and when every name has the same number on both, it's a plain cast. A value missing from the destination is a build error ([CAST016](#diagnostics)). An enum maps to its name as a `string`, and a `string` to the member with that name (`Enum.Parse` for any other, which throws on an unknown name). Nullable enums and collections of enums work too, and projections write the conversion as `?:`, which Entity Framework Core turns into `CASE` |
| Built-in conversions | Numbers, `bool`, `char`, `Guid`, `DateTime`, `DateTimeOffset`, `TimeSpan`, `DateOnly` and `TimeOnly` map to a `string` and back. The text never depends on the current culture: it's written with the invariant culture, in formats that read back to the same value (`2026-12-10T16:27:16.1230000Z` for a `DateTime`, every digit of a `double`), and read with `Parse`, which throws on text that isn't a value. `DateTime` maps to `DateOnly` (the time is dropped) and back (at midnight), and `TimeSpan` to `TimeOnly` and back. Nullable values and collections work too. In projections, Entity Framework runs the conversions on the rows it reads |
| Custom conversion | `[MapWith(typeof(Converters), nameof(Read), nameof(Write))]` on either property. `Read` converts from the class with `[MapsTo]` to its target, and `Write` converts back. Both are static methods, checked at compile time |
| Values computed from the whole source | A `[MapWith]` method can take the object mapped from instead of one value: `static bool HasKey(Model model)` with `[MapWith(typeof(Converters), nameof(Converters.HasKey))]` on `ModelReply.HasKey` gives `HasKey = Converters.HasKey(source)`. The other type needs no property for it, and it's left alone on the way back. In projections, the method runs on the rows read, so Entity Framework reads every column of that type |
| Conversion, on types you don't own | `[assembly: MapWith(typeof(ModelReply), nameof(ModelReply.HasKey), typeof(Converters), nameof(Converters.HasKey))]` does the same as `[MapWith]` on the property, in every mapping of that type in the project. It can name a second method for the way back |
| Values the caller gives | `[MapsTo(typeof(Review), Inputs = new[] { nameof(Review.UserName) })]` adds a parameter to each method that creates or updates a `Review`: `entity.ToReview(userName)`, `entity.ToReview(review, userName)`, `entities.ToReviewList(userName)` and `query.ProjectToReview(userName)`, where Entity Framework Core makes it a query parameter. Nothing is read from the property on the way back. A nested mapping has no values to give, so a property can't be mapped by a method with inputs ([CAST028](#diagnostics)) |
| Init-only and `required` properties | Supported: the generated code uses object initializers |
| Constructors and positional records | A type with no parameterless constructor is created through the constructor with the most parameters. Each parameter takes the property with the same name, ignoring case (`id` gets `Id`), so `record ProductDto(int Id, string Name)` works, as do `[property: MapFrom]` and `[MapWith]`. Properties the constructor doesn't set go in an object initializer |
| Inherited properties | Included |
| Nullable reference and value types | Checked: a value that can be null won't go into a property that can't hold it ([CAST004](#diagnostics)), whether it's a `string?` going to a `string` or an `int?` going to an `int`. Make the destination nullable, or say what null becomes with `[MapWith]` |

The generator writes the attributes into your project. If two projects that share internals both use Castaway,
define `CASTAWAY_NO_ATTRIBUTES` in one of them.

## Performance

Castaway writes concrete, non-generic code. Every property is a direct assignment, every nested type is a direct
static call that the JIT is asked to inline, and every collection is a loop over a known count. Nothing runs through reflection, delegates,
dictionaries or generic dispatch, so there's no startup cost and nothing to warm up. (Only
`PreserveReferences` and updates that match list items by key use a dictionary, to find objects.) On .NET 8 and later, lists are
filled through `CollectionsMarshal` spans.

Measured with BenchmarkDotNet 0.15.8 on .NET 10, AMD Ryzen 9 5900X, Linux. Mean time per mapping (lower is better);
every mapper allocates the same memory. "Nested" is an order with a customer, N lines and a list of three tags, and
every mapper copies the lists rather than sharing them (Mapperly with `UseDeepCloning`).

| Scenario | Hand-written | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|
| Flat, 10 properties | 11.2 ns | **10.1 ns** | 11.2 ns | 20.8 ns |
| Nested, 1 line | **60.3 ns** | 61.9 ns | 68.7 ns | 85.0 ns |
| Nested, 20 lines | 218.8 ns | **198.3 ns** | 222.1 ns | 229.3 ns |
| Nested, 500 lines | 4,162 ns | **3,756 ns** | 4,128 ns | 4,041 ns |

For a flat object, Castaway is the same code you'd write by hand. Its methods are marked
`MethodImplOptions.AggressiveInlining`, so the JIT copies them into the caller instead of calling them, which it
won't do by itself for a method this size. For lists it's about 10% faster than the usual hand-written loop at 20
and 500 items: each item's mapping is inlined into the loop, and the new list is filled through a span instead of
calling `Add` for each item. For a one-item list that setup costs a couple of nanoseconds.

The same objects mapped to positional records (`record PersonRecord(int Id, ...)`, and an order record with a
customer record and a list of line records) go through each record's constructor:

| Records | Hand-written | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|
| Flat, 10 parameters | 10.5 ns | **10.3 ns** | 10.6 ns | 18.8 ns |
| Nested, 1 line | **45.8 ns** | 47.4 ns | 48.6 ns | 81.0 ns |
| Nested, 20 lines | 207.8 ns | **192.1 ns** | 200.6 ns | 366.1 ns |
| Nested, 500 lines | 4,069 ns | **3,794 ns** | 3,975 ns | 7,452 ns |

A flat record is a tie between the generators and hand-written code: the differences are within the measurement
error. With lists, Castaway is 8% faster than the hand-written loop at 20 items and 7% faster at 500.

Collections read through an interface (`IEnumerable<T>`, `IReadOnlyList<T>` and the like) usually hold a list or
an array underneath. Castaway checks for those and reads them directly, sizes the result from the count when it's
known (including `Enumerable.TryGetNonEnumeratedCount` on .NET 6+), creates sets at their final size where the
framework allows it, and returns the shared `Array.Empty<T>()` for an empty array. "Shapes" maps an
`IEnumerable<T>` to an array, an `IReadOnlyList<T>` to a list, a list to a set, and an empty list, compared with
the loops most people write by hand:

| Shapes | Hand-written | Castaway | Allocated (hand-written / Castaway) |
|---|---:|---:|---:|
| 20 items each | 1,058 ns | **884 ns** | 4.52 KB / **3.91 KB** |
| 500 items each | 22,774 ns | **20,938 ns** | 96.84 KB / **88.63 KB** |

A whole list of flat objects (`people.ToPersonDtoList()`, the ten-property `Person` above) is compared with the
usual sized loop, with the `Select(p => p.ToPersonDto()).ToList()` it replaces, and with the other mappers' list
methods:

| List | Hand-written | `Select().ToList()` | Castaway | Mapperly 4.3 | Mapster 10.0 |
|---|---:|---:|---:|---:|---:|
| 20 items | 290.7 ns | 275.1 ns | **254.6 ns** | 274.5 ns | **254.5 ns** |
| 500 items | 6,791 ns | 6,237 ns | **5,747 ns** | 6,589 ns | 6,012 ns |

Most of the time goes into creating each object. Castaway ties Mapster at 20 items and is the fastest at 500: 15%
faster than the hand-written loop, which calls a mapping method the JIT doesn't inline, and 8% faster than
`Select().ToList()`, which also allocates more.

AutoMapper isn't in the comparison: from version 15 it's commercially licensed, and every earlier (MIT-licensed)
version has open security advisories.

Run them yourself:

```sh
dotnet run -c Release --project src/Castaway.Benchmarks -- --filter '*'
```

## Diagnostics

Every problem is a build error with a message that says what to do. For the common ones, the editor offers a quick
fix (Ctrl+. in Visual Studio and VS Code):

| Id | Quick fix |
|---|---|
| CAST001 | Mark the property `[MapIgnore]`, or add it to the other type with the same type, when that type is in your code |
| CAST002 | Remove the `[MapFrom]` |
| CAST014 | Add the property the constructor parameter needs to the type mapped from |
| CAST016 | Add the missing member to the enum mapped to |
| CAST029 | Remove `required` from the property |

An editor shows the generator's diagnostics after it runs again, which can wait until the file is saved.

| Id | When |
|---|---|
| CAST001 | A settable property has no match on the other type. Add it there, mark it `[MapIgnore]`, or name it in `Ignore` on `[MapsTo]` |
| CAST002 | `[MapFrom]` names a property, or a path with a part, that doesn't exist |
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
| CAST015 | A property is only read by flattening, and the way back can't rebuild it: its type has no constructor without parameters, or none of the properties flattened from it can be set |
| CAST016 | An enum member has no member with the same name on the enum it maps to |
| CAST017 | `[assembly: MapsTo]` names one type instead of two |
| CAST018 | `[MapsTo]` on a class names two types instead of one |
| CAST019 | `Namespace` on `[MapsTo]` isn't a namespace |
| CAST020 | A mapping is set to `MapperAccessibility.Public`, but one of its types isn't public |
| CAST021 | `Ignore` or `Inputs` on `[MapsTo]` names a property that neither type has |
| CAST022 | `[MapValue]` gives a value the property can't hold, or sits on a property that can't be set |
| CAST023 | A property has two attributes that say different things about where its value comes from |
| CAST024 | `[MapOrderBy]` can't order the property: it isn't a collection, its items can be null or have no such property, or it's converted as a whole |
| CAST025 | `[MapFromParent]` can't be filled: the type holding the object has no such property, the types differ, or the property can't be set afterwards |
| CAST026 | `[MapWith]` is in the wrong form for a property or the assembly, names a property that doesn't exist, or is the property's second one |
| CAST027 | `Inputs` on `[MapsTo]` names a property that can't be a parameter: it can't be set, the mapping only reads its type, or something else fills it |
| CAST028 | A nested object or collection would be mapped by a method that takes `Inputs` |
| CAST029 | A `required` property is left out of a type the mapping creates, by `[MapIgnore]`, `Ignore` or `[MapFromParent]` |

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
class, or a mapping it calls (directly or through another), changes, so it stays out of the way of the editor in large solutions.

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
Yes. Castaway maps plain C# classes, so it works anywhere they do. For Entity Framework Core it also writes
`IQueryable` projections (`db.Products.ProjectToProductDto()`), so a query reads only the columns a DTO needs, and
update methods that keep the entities it tracks.

**I'm coming from AutoMapper or Mapperly. What's the Castaway way?**

| AutoMapper | Mapperly | Castaway |
|---|---|---|
| `CreateMap<ProductEntity, Product>()` | A `[Mapper]` partial class with a method | `[MapsTo(typeof(Product))]` on `ProductEntity` |
| `.ReverseMap()` | A second method | Both ways by default; `Direction` for one |
| `mapper.Map<Product>(entity)` | `mapper.ToProduct(entity)` | `entity.ToProduct()` |
| `mapper.Map<List<Product>>(entities)` | A method returning a list | `entities.ToProductList()` |
| `mapper.Map(dto, entity)` | A void method with a `[MappingTarget]` parameter | `dto.ToProductEntity(entity)` |
| `ForMember(d => d.X, o => o.MapFrom(s => s.Y))` | `[MapProperty]` | `[MapFrom(nameof(Y))]` |
| `ForMember(d => d.X, o => o.Ignore())` | `[MapperIgnoreTarget]`, `[MapperIgnoreSource]` | `[MapIgnore]` |
| `ConvertUsing`, value converters | A method you write in the mapper | `[MapWith]` |
| `AssertConfigurationIsValid()` | Warnings for unmapped properties | Build errors ([diagnostics](#diagnostics)) |
| `ProjectTo<Product>()` | An `IQueryable` method | `query.ProjectToProduct()` |

## Roadmap

These aren't supported yet, most useful first:

- Derived types: a property declared as a base class mapped by the type its value actually has
- Methods that run before or after the generated mapping, for what attributes can't say
- A setting to leave unmatched properties unset, per mapping, for a small DTO taken from a large entity
- A value to use when the source is null
- Matching names ignoring case, or across conventions (`customer_name` to `CustomerName`)
- Copying all of a nested object's properties onto the outer type (`Order.Customer.Name` to `OrderDto.Name`) without
  naming each in `[MapFrom]`
- Dictionaries (they're assigned as they are, not copied)
- More collection types: `ImmutableArray<T>`, `ImmutableList<T>`, `ReadOnlyCollection<T>`, `Stack<T>`, `Queue<T>`
- Generic types
- Async conversions
- Copying a type to itself (a deep clone)
- Public fields as well as properties
- A set of examples and revamped docs: small runnable projects for common uses (an ASP.NET Core API with Entity
  Framework Core, a Blazor app, moving from AutoMapper), each showing the classes, the call and the code Castaway
  writes side by side, so it's easy to see how it fits your project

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
[CONTRIBUTING.md](https://github.com/FreeReins/Castaway/blob/main/.github/CONTRIBUTING.md), and run `scripts/check.sh`
before opening a pull request.

## Support the project

If Castaway saves you time, ⭐ [star the repository](https://github.com/FreeReins/Castaway) so other .NET developers
can find it, or [buy me a coffee](https://buymeacoffee.com/strifer.btw).

## License

[MIT](https://github.com/FreeReins/Castaway/blob/main/LICENSE)
