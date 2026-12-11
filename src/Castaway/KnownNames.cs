namespace Castaway;

/// <summary>The metadata names of the attributes the generator reads.</summary>
internal static class KnownNames
{
    public const string MapsTo = "Castaway.MapsToAttribute";
    public const string MapperDefaults = "Castaway.MapperDefaultsAttribute";
    public const string MapFrom = "Castaway.MapFromAttribute";
    public const string MapFromParent = "Castaway.MapFromParentAttribute";
    public const string MapIgnore = "Castaway.MapIgnoreAttribute";
    public const string MapOrderBy = "Castaway.MapOrderByAttribute";
    public const string MapValue = "Castaway.MapValueAttribute";
    public const string MapWith = "Castaway.MapWithAttribute";

    /// <summary>The name as written in brackets: <c>MapFrom</c> for <c>Castaway.MapFromAttribute</c>.</summary>
    public static string Short(string name) => name.Substring("Castaway.".Length, name.Length - "Castaway.Attribute".Length);
}
