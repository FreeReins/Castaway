using Microsoft.CodeAnalysis;

namespace Castaway;

/// <summary>Every diagnostic the generator reports. Messages say what's wrong and what to do.</summary>
internal static class Diagnostics
{
    public static readonly DiagnosticDescriptor UnmatchedProperty = Error(
        "CAST001",
        "Property has no match",
        "{0}.{1} has no match on {2}. Add it there, or mark it [MapIgnore].");

    public static readonly DiagnosticDescriptor MapFromMissing = Error(
        "CAST002",
        "[MapFrom] names a missing property",
        "{0}.{1} has [MapFrom(\"{2}\")], but {3} has no property named {2}. Fix the name, or remove the attribute.");

    public static readonly DiagnosticDescriptor ConverterInvalid = Error(
        "CAST003",
        "[MapWith] method is missing or has the wrong signature",
        "[MapWith] on {0} needs a static method {1}.{2} that takes {3} and returns {4}. Add it, or fix the name.");

    public static readonly DiagnosticDescriptor NullableToNonNullable = Error(
        "CAST004",
        "A value that can be null goes to one that can't",
        "{0} can be null, but {1} can't. Make {1} nullable, or convert it with [MapWith].");

    public static readonly DiagnosticDescriptor NoConversion = Error(
        "CAST005",
        "No mapping between the property types",
        "{0} is {1} and {2} is {3}, and there's no mapping between them. Add [MapsTo] to one of the types, or convert it with [MapWith].");

    public static readonly DiagnosticDescriptor TypeNotAccessible = Error(
        "CAST006",
        "Type is not accessible",
        "{0} must be public or internal to be mapped. Make it public or internal.");

    public static readonly DiagnosticDescriptor NotCreatable = Error(
        "CAST007",
        "Type can't be created",
        "{0} needs a public or internal constructor, and can't be abstract, to be mapped to. Add one, or map only the other way with Direction.");

    public static readonly DiagnosticDescriptor GenericNotSupported = Error(
        "CAST008",
        "Generic types aren't supported",
        "{0} is generic, and generic types can't be mapped yet. Map a non-generic type instead.");

    public static readonly DiagnosticDescriptor ConverterMissingFrom = Error(
        "CAST009",
        "[MapWith] has no method for the way back",
        "[MapWith] on {0} names no method to convert from {1} back to {2}. Add a second method name, or set Direction = MapDirection.To on [MapsTo].");

    public static readonly DiagnosticDescriptor DuplicateMethod = Error(
        "CAST010",
        "Two mappings make the same method",
        "Two mappings in {0} would both make a method named {1} that takes {2}. Set ToMethod or FromMethod on one of them.");

    public static readonly DiagnosticDescriptor ConverterOnBothSides = Error(
        "CAST011",
        "[MapWith] on both properties",
        "{0} and {1} both have [MapWith]. Keep it on one of them.");

    public static readonly DiagnosticDescriptor ClassNameClash = Error(
        "CAST012",
        "Two types would get the same mapping class",
        "Castaway would write a class named {0} for both {1} and {2}. Rename one of the types.");

    public static readonly DiagnosticDescriptor AmbiguousConstructor = Error(
        "CAST013",
        "Constructor to use is ambiguous",
        "{0} has {1} constructors with {2} parameters, so Castaway can't tell which to use. Make all but one of them private, or add a parameterless constructor.");

    public static readonly DiagnosticDescriptor UnmatchedParameter = Error(
        "CAST014",
        "Constructor parameter has no match",
        "{0}({1}) has no match on {2}. Add a property named {3} to {2}, or link one with [MapFrom]. Constructor parameters can't be ignored.");

    public static readonly DiagnosticDescriptor FlattenedOneWay = Error(
        "CAST015",
        "Flattened property can't be mapped back",
        "{0}.{1} is flattened into {2}.{3}, but flattened values can't be unflattened yet, so mapping back from {2} would leave {0}.{1} unset. Set Direction = MapDirection.{4} on [MapsTo], or add a property named {1} to {2}.");

    public static readonly DiagnosticDescriptor EnumMemberMissing = Error(
        "CAST016",
        "Enum member has no match",
        "{0} has no member named {1}, so {2} can't be mapped to {3} by name. Add {1} to {0}, or convert the property with [MapWith].");

    public static readonly DiagnosticDescriptor AssemblyNeedsTwoTypes = Error(
        "CAST017",
        "[assembly: MapsTo] names one type",
        "[assembly: MapsTo] names one type, but on the assembly it needs two: the type to map from, then the type to map to. Add the other type, or put [MapsTo] on the class to map from instead.");

    public static readonly DiagnosticDescriptor ClassTakesOneType = Error(
        "CAST018",
        "[MapsTo] on a class names two types",
        "[MapsTo] on {0} names two types, but on a class it takes only the type to map to, since {0} is the type mapped from. Remove the first type, or move the attribute to the assembly.");

    private static DiagnosticDescriptor Error(string id, string title, string message) =>
        new(id, title, message, "Castaway", DiagnosticSeverity.Error, isEnabledByDefault: true);
}
