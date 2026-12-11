namespace Castaway.Tests;

/// <summary>
/// <c>[MapValue]</c>: a flag only the contract has, every kind of constant, constructor parameters, a property set
/// only on creation, the same type as a source, and a nested object inside a projection.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Values</c>.
/// </summary>
internal static class ValuesSource
{
    public const string Text = """
        using System.Collections.Generic;
        using System.Linq;
        using Castaway;
        using Values;

        namespace Values
        {
            [System.Flags]
            public enum Origin { None = 0, Row = 1, @default = 2, File = 4 }

            [MapsTo(typeof(Settings))]
            public class SettingsEntity
            {
                [MapIgnore]
                public int Id { get; set; } = 1;
                public int People { get; set; }
                public List<RuleEntity> Rules { get; set; } = new();
            }

            public class Settings
            {
                public int People { get; set; } = 2;
                public List<Rule> Rules { get; set; } = new();

                [MapValue(true)]
                public bool IsSaved { get; set; }
            }

            [MapsTo(typeof(Rule))]
            public class RuleEntity
            {
                public string Name { get; set; } = "";
            }

            public record Rule(string Name, [property: MapValue(Origin.Row)] Origin Origin, [property: MapValue(null)] string? Note);

            [MapsTo(typeof(Constants))]
            public class Empty
            {
            }

            public class Constants
            {
                [MapValue("a \"quoted\"\n\\line")]
                public string Text { get; set; } = "";
                [MapValue('\'')]
                public char Letter { get; set; }
                [MapValue(1)]
                public byte Small { get; set; }
                [MapValue((short)-3)]
                public short Negative { get; set; }
                [MapValue(7)]
                public decimal Money { get; set; }
                [MapValue(1.5f)]
                public float Single { get; set; }
                [MapValue(0.1)]
                public double? Double { get; init; }
                [MapValue(double.NaN)]
                public double NotANumber { get; set; }
                [MapValue(long.MinValue)]
                public long Long { get; set; }
                [MapValue(ulong.MaxValue)]
                public ulong Unsigned { get; set; }
                [MapValue(Origin.@default)]
                public Origin Keyword { get; set; }
                [MapValue(Origin.Row | Origin.File)]
                public Origin? Both { get; set; }
                [MapValue(null)]
                public int? Nothing { get; set; } = 5;
                [MapValue(3u)]
                public object? Boxed { get; set; }
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var entity = new SettingsEntity { Id = 1, People = 4, Rules = { new RuleEntity { Name = "r" } } };
                var settings = entity.ToSettings();
                if (!settings.IsSaved || settings.People != 4 || settings.Rules.Single() != new Rule("r", Origin.Row, null)) return "values not set";
                if (entity.ToSettings().ToSettingsEntity().People != 4) return "way back lost";

                var defaults = new Settings();
                entity.ToSettings(defaults);
                if (!defaults.IsSaved) return "update didn't set it";
                if (!new[] { entity }.ToSettingsList().Single().IsSaved) return "list didn't set it";

                var projected = new[] { entity }.AsQueryable().ProjectToSettings().Single();
                if (!projected.IsSaved || projected.Rules.Single().Origin != Origin.Row) return "projection didn't set it";

                var all = new Empty().ToConstants();
                if (all.Text != "a \"quoted\"\n\\line" || all.Letter != '\'' || all.Small != 1 || all.Negative != -3 || all.Money != 7m) return "simple constants wrong";
                if (all.Single != 1.5f || all.Double != 0.1 || !double.IsNaN(all.NotANumber) || all.Long != long.MinValue || all.Unsigned != ulong.MaxValue) return "number constants wrong";
                return all.Keyword == Origin.@default && all.Both == (Origin.Row | Origin.File) && all.Nothing is null && all.Boxed is uint ? "ok" : "enum constants wrong";
            }
        }
        """;
}
