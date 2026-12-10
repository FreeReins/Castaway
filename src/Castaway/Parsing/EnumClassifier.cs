using System.Collections.Generic;
using System.Globalization;
using Castaway.Model;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Parsing;

/// <summary>
/// Converts an enum to a different enum by name, an enum to its name as a <c>string</c>, and a <c>string</c> to an
/// enum. Each conversion is decided here, from the members both types declare.
/// </summary>
internal static class EnumClassifier
{
    /// <summary>
    /// True when <paramref name="from"/> to <paramref name="to"/> is an enum conversion. <paramref name="conversion"/>
    /// is then what to write, or null when a diagnostic says why it can't be. <paramref name="allowNullable"/> is false
    /// for collection items, which convert only when neither is a <c>Nullable&lt;T&gt;</c>.
    /// </summary>
    public static bool TryClassify(
        ITypeSymbol from,
        ITypeSymbol to,
        bool allowNullable,
        (string From, string To) labels,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics,
        out EnumConversion? conversion)
    {
        conversion = null;
        var fromCore = Core(from);
        var toCore = Core(to);
        if (!allowNullable && (!ReferenceEquals(fromCore, from) || !ReferenceEquals(toCore, to)))
        {
            return false;
        }

        var fromEnum = fromCore.TypeKind == TypeKind.Enum;
        var toEnum = toCore.TypeKind == TypeKind.Enum;
        var fromText = fromCore.SpecialType == SpecialType.System_String;
        var toText = toCore.SpecialType == SpecialType.System_String;
        if (!(fromEnum && toEnum && !SymbolEqualityComparer.Default.Equals(fromCore, toCore)) && !(fromEnum && toText) && !(fromText && toEnum))
        {
            return false;
        }

        if (MayBeNull(from) && !CanHoldNull(to))
        {
            diagnostics.Add(DiagnosticInfo.Create(Diagnostics.NullableToNonNullable, location, labels.From, labels.To));
            return true;
        }

        var fromName = TypeFacts.NonNullCodeName(fromCore);
        var toName = TypeFacts.NonNullCodeName(toCore);
        if (toText)
        {
            conversion = new EnumConversion(EnumMode.ToText, fromName, toName, Named(fromCore, fromName, name => SymbolDisplay.FormatLiteral(name, quote: true)));
        }
        else if (fromText)
        {
            var cases = new List<EnumCase>();
            foreach (var field in Fields(toCore))
            {
                cases.Add(new EnumCase(SymbolDisplay.FormatLiteral(field.Name, quote: true), Member(toName, field.Name)));
            }

            conversion = new EnumConversion(EnumMode.FromText, fromName, toName, new EquatableArray<EnumCase>([.. cases]));
        }
        else
        {
            conversion = ByName(fromCore, toCore, fromName, toName, labels, location, diagnostics);
        }

        return true;
    }

    /// <summary>
    /// The conversion between two enums, or null when a source value has no member of the same name on the
    /// destination (CAST016). When every name has the same number on both, it's a cast.
    /// </summary>
    private static EnumConversion? ByName(
        ITypeSymbol from,
        ITypeSymbol to,
        string fromName,
        string toName,
        (string From, string To) labels,
        LocationInfo? location,
        List<DiagnosticInfo> diagnostics)
    {
        var targets = new Dictionary<string, string>();
        foreach (var field in Fields(to))
        {
            targets[field.Name] = Number(field);
        }

        var cast = true;
        var failed = false;
        foreach (var group in Groups(from))
        {
            var matched = false;
            foreach (var field in group)
            {
                if (targets.TryGetValue(field.Name, out var number))
                {
                    matched = true;
                    cast &= number == Number(field);
                }
                else
                {
                    cast = false;
                }
            }

            if (!matched)
            {
                failed = true;
                diagnostics.Add(DiagnosticInfo.Create(
                    Diagnostics.EnumMemberMissing, location, TypeFacts.Display(to), group[0].Name, labels.From, labels.To));
            }
        }

        if (failed)
        {
            return null;
        }

        return cast
            ? new EnumConversion(EnumMode.Cast, fromName, toName, EquatableArray<EnumCase>.Empty)
            : new EnumConversion(EnumMode.ByName, fromName, toName, Named(from, fromName, name => Member(toName, name), targets));
    }

    /// <summary>
    /// One case per value of <paramref name="type"/>: a value with several names takes the first one declared, or,
    /// with <paramref name="only"/>, the first one that's a key of it.
    /// </summary>
    private static EquatableArray<EnumCase> Named(
        ITypeSymbol type,
        string typeName,
        System.Func<string, string> to,
        Dictionary<string, string>? only = null)
    {
        var cases = new List<EnumCase>();
        foreach (var group in Groups(type))
        {
            var field = only is null ? group[0] : group.Find(f => only.ContainsKey(f.Name));
            cases.Add(new EnumCase(Member(typeName, field.Name), to(field.Name)));
        }

        return new EquatableArray<EnumCase>([.. cases]);
    }

    /// <summary>The members of an enum, grouped by value in the order each value first appears.</summary>
    private static List<List<IFieldSymbol>> Groups(ITypeSymbol type)
    {
        var groups = new List<List<IFieldSymbol>>();
        var byNumber = new Dictionary<string, List<IFieldSymbol>>();
        foreach (var field in Fields(type))
        {
            var number = Number(field);
            if (!byNumber.TryGetValue(number, out var group))
            {
                group = new List<IFieldSymbol>();
                byNumber.Add(number, group);
                groups.Add(group);
            }

            group.Add(field);
        }

        return groups;
    }

    private static IEnumerable<IFieldSymbol> Fields(ITypeSymbol type)
    {
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { HasConstantValue: true } field)
            {
                yield return field;
            }
        }
    }

    private static string Number(IFieldSymbol field) => System.Convert.ToString(field.ConstantValue, CultureInfo.InvariantCulture)!;

    /// <summary><c>Type.Name</c>, with <c>@</c> before a name that's a keyword.</summary>
    private static string Member(string typeName, string name) =>
        typeName + "." + (SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None ? name : "@" + name);

    /// <summary>The type, or <c>T</c> for a <c>Nullable&lt;T&gt;</c>.</summary>
    private static ITypeSymbol Core(ITypeSymbol type) =>
        type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } named ? named.TypeArguments[0] : type;

    /// <summary>A <c>Nullable&lt;T&gt;</c>, or a string declared nullable (<c>string?</c>).</summary>
    private static bool MayBeNull(ITypeSymbol type) =>
        type.IsReferenceType ? type.NullableAnnotation == NullableAnnotation.Annotated : !ReferenceEquals(Core(type), type);

    /// <summary>A <c>Nullable&lt;T&gt;</c>, or a string not declared non-nullable.</summary>
    private static bool CanHoldNull(ITypeSymbol type) => TypeFacts.IsNullable(type);
}
