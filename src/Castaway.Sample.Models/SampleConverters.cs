using System.Collections.Generic;

namespace Castaway.Sample.Models
{
    /// <summary>Converts the comma-separated tags column to a list and back.</summary>
    internal static class SampleConverters
    {
        public static IReadOnlyList<string> SplitTags(string tags) =>
            string.IsNullOrEmpty(tags) ? new string[0] : tags.Split(',');

        public static string JoinTags(IReadOnlyList<string> tags) => string.Join(",", tags);
    }
}
