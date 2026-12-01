using Microsoft.CodeAnalysis;

namespace Castaway.Model;

/// <summary>Framework APIs the generated code uses when the project's target framework has them.</summary>
/// <param name="CollectionsMarshal">True when <c>CollectionsMarshal.SetCount</c> exists (.NET 8+).</param>
/// <param name="SetCapacity">True when <c>HashSet&lt;T&gt;</c> has a capacity constructor (not in netstandard2.0).</param>
/// <param name="NonEnumeratedCount">True when <c>Enumerable.TryGetNonEnumeratedCount</c> exists (.NET 6+).</param>
internal sealed record FrameworkFeatures(bool CollectionsMarshal, bool SetCapacity, bool NonEnumeratedCount)
{
    public static FrameworkFeatures Read(Compilation compilation)
    {
        var marshal = compilation.GetTypeByMetadataName("System.Runtime.InteropServices.CollectionsMarshal");
        var set = compilation.GetTypeByMetadataName("System.Collections.Generic.HashSet`1");
        var enumerable = compilation.GetTypeByMetadataName("System.Linq.Enumerable");
        return new FrameworkFeatures(
            CollectionsMarshal: Usable(marshal, compilation) && !marshal!.GetMembers("SetCount").IsEmpty,
            SetCapacity: Usable(set, compilation) && HasCapacityConstructor(set!),
            NonEnumeratedCount: Usable(enumerable, compilation) && !enumerable!.GetMembers("TryGetNonEnumeratedCount").IsEmpty);
    }

    private static bool Usable(INamedTypeSymbol? type, Compilation compilation) =>
        type is not null && compilation.IsSymbolAccessibleWithin(type, compilation.Assembly);

    private static bool HasCapacityConstructor(INamedTypeSymbol set)
    {
        foreach (var constructor in set.InstanceConstructors)
        {
            if (constructor.DeclaredAccessibility == Accessibility.Public
                && constructor.Parameters.Length == 1
                && constructor.Parameters[0].Type.SpecialType == SpecialType.System_Int32)
            {
                return true;
            }
        }

        return false;
    }
}
