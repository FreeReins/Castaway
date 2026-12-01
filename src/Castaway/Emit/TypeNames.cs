namespace Castaway.Emit;

/// <summary>The framework types the generated code names, fully qualified.</summary>
internal static class TypeNames
{
    public const string Marshal = "global::System.Runtime.InteropServices.CollectionsMarshal";

    public const string ToArray = "global::System.Linq.Enumerable.ToArray";

    public const string TryGetNonEnumeratedCount = "global::System.Linq.Enumerable.TryGetNonEnumeratedCount";

    public static string EmptyArray(string item) => $"global::System.Array.Empty<{item}>()";

    public static string List(string item) => $"global::System.Collections.Generic.List<{item}>";

    public static string HashSet(string item) => $"global::System.Collections.Generic.HashSet<{item}>";
}
