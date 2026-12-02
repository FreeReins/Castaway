namespace Castaway.Emit;

/// <summary>The framework types the generated code names, fully qualified.</summary>
internal static class TypeNames
{
    public const string Marshal = "global::System.Runtime.InteropServices.CollectionsMarshal";

    /// <summary>
    /// Lets the JIT inline a mapping into the loop that calls it for each item, which it won't do by itself for a
    /// method this size. It's in every framework, netstandard2.0 included.
    /// </summary>
    public const string AggressiveInlining =
        "[global::System.Runtime.CompilerServices.MethodImpl(global::System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]";

    public const string ToArray = "global::System.Linq.Enumerable.ToArray";

    public const string TryGetNonEnumeratedCount = "global::System.Linq.Enumerable.TryGetNonEnumeratedCount";

    public static string EmptyArray(string item) => $"global::System.Array.Empty<{item}>()";

    public static string Enumerable(string item) => $"global::System.Collections.Generic.IEnumerable<{item}>";

    public static string List(string item) => $"global::System.Collections.Generic.List<{item}>";

    public static string HashSet(string item) => $"global::System.Collections.Generic.HashSet<{item}>";
}
