using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Parsing;

/// <summary>
/// What one mapping says about properties beyond their names: the ones left out, by <c>[MapIgnore]</c> or by name in
/// <c>Ignore</c> on <c>[MapsTo]</c>, and the ones with a value of their own. Used only while parsing, never cached.
/// </summary>
internal sealed class PairRules
{
    /// <summary>The values of <c>MapDirection</c>.</summary>
    private const int To = 1;
    private const int From = 2;

    private readonly HashSet<string> ignored;

    private readonly int direction;

    private PairRules(HashSet<string> ignored, List<string> inputs, int direction)
    {
        this.ignored = ignored;
        this.direction = direction;
        Inputs = inputs;
    }

    /// <summary>The properties whose value the caller gives, as named in <c>Inputs</c> on <c>[MapsTo]</c>.</summary>
    public List<string> Inputs { get; }

    /// <summary>Reads the rules, and reports a name that matches no property of either type.</summary>
    public static PairRules Read(
        INamedTypeSymbol source, INamedTypeSymbol target, AttributeData attribute, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        var sourceProperties = TypeFacts.Properties(source);
        var targetProperties = TypeFacts.Properties(target);
        List<string> Names(string setting)
        {
            var names = new List<string>();
            foreach (var name in AttributeReader.Names(attribute, setting))
            {
                if (names.Contains(name))
                {
                    continue;
                }

                names.Add(name);
                if (!sourceProperties.Exists(p => p.Name == name) && !targetProperties.Exists(p => p.Name == name))
                {
                    diagnostics.Add(DiagnosticInfo.Create(Diagnostics.UnknownName, location, setting, name, source.Name, target.Name));
                }
            }

            return names;
        }

        var ignored = new HashSet<string>(Names("Ignore"));
        var inputs = Names("Inputs");
        var rules = new PairRules(ignored, inputs, AttributeReader.Named(attribute, "Direction") as int? ?? 0);
        foreach (var name in inputs)
        {
            // On a type that's only read, there's no method to give the value to.
            var read = !rules.Goes(false) ? (source, sourceProperties, targetProperties) : (target, targetProperties, sourceProperties);
            if (!(rules.Goes(true) && rules.Goes(false)) && read.Item2.Exists(p => p.Name == name) && !read.Item3.Exists(p => p.Name == name))
            {
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.InputInvalid, location, $"{read.Item1.Name}.{name}", $"this mapping only reads {read.Item1.Name}. Use Ignore to leave it out"));
            }
        }

        ConverterAttribute.CheckProperties(source, location, diagnostics);
        ConverterAttribute.CheckProperties(target, location, diagnostics);
        ReportConflicts(source, sourceProperties, location, diagnostics);
        ReportConflicts(target, targetProperties, location, diagnostics);
        return rules;
    }

    /// <summary>True when every direction the mapping goes leaves out <paramref name="property"/> of one of the two types.</summary>
    public bool IsIgnored(IPropertySymbol property) =>
        (!Goes(true) || IsIgnored(property, true)) && (!Goes(false) || IsIgnored(property, false));

    /// <summary>True when the mapping goes this way, going by its <c>Direction</c>.</summary>
    public bool Goes(bool forward) => direction != (forward ? From : To);

    /// <summary>True when mapping this way leaves out <paramref name="property"/>, by name or by <c>[MapIgnore]</c>.</summary>
    public bool IsIgnored(IPropertySymbol property, bool forward)
    {
        if (ignored.Contains(property.Name))
        {
            return true;
        }

        return AttributeReader.Find(property, KnownNames.MapIgnore) is { } attribute
            && (AttributeReader.Named(attribute, "Direction") as int? ?? 0) != (forward ? From : To);
    }

    /// <summary>True when mapping this way leaves out either property of the link.</summary>
    public bool Skips(PropertyLink link, bool forward) => IsIgnored(link.Source, forward) || IsIgnored(link.Target, forward);

    /// <summary>
    /// True when mapping this way leaves out the flattened value, whether it's filled or rebuilds its root. A path named
    /// in <c>[MapFrom]</c> is read even from a root that's left out, which is then only not rebuilt.
    /// </summary>
    public bool Skips(FlatLink flat, bool forward) =>
        IsIgnored(flat.To, forward) || (IsIgnored(flat.Root, forward) && !(flat.IsNamed && flat.Forward == forward));

    /// <summary>
    /// True when <paramref name="property"/> has no partner on the other type to copy to or from: it's left out, or an
    /// attribute or the caller says where its value comes from instead.
    /// </summary>
    public bool IsUnlinked(IPropertySymbol property) =>
        IsIgnored(property) || Inputs.Contains(property.Name) || AttributeReader.Has(property, KnownNames.MapValue) || AttributeReader.Has(property, KnownNames.MapFromParent);

    /// <summary>Reports attributes on one property that each say where its value comes from.</summary>
    private static void ReportConflicts(
        INamedTypeSymbol type, List<IPropertySymbol> properties, LocationInfo? location, List<DiagnosticInfo> diagnostics)
    {
        foreach (var property in properties)
        {
            var name = AttributeReader.Has(property, KnownNames.MapValue) ? KnownNames.MapValue : KnownNames.MapFromParent;
            if (!AttributeReader.Has(property, name))
            {
                continue;
            }

            foreach (var other in new[] { KnownNames.MapFrom, KnownNames.MapWith, KnownNames.MapIgnore, KnownNames.MapFromParent })
            {
                if (other != name && AttributeReader.Has(property, other))
                {
                    diagnostics.Add(DiagnosticInfo.Create(
                        Diagnostics.AttributeConflict,
                        MemberClassifier.LocationOf(property, location),
                        $"{type.Name}.{property.Name}",
                        KnownNames.Short(name),
                        KnownNames.Short(other)));
                }
            }
        }
    }
}
