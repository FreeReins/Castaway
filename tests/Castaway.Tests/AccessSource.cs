namespace Castaway.Tests;

/// <summary>
/// <c>Accessibility</c> and <c>Namespace</c> on <c>[MapsTo]</c>, with an assembly default of internal: an internal
/// class in the project's namespace, a mapping that stays public, and one source type whose mappings go in two
/// namespaces.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Access</c>.
/// </summary>
internal static class AccessSource
{
    public const string Text = """
        using System.Collections.Generic;
        using System.Linq;
        using System.Reflection;
        using App.Mapping;
        using Castaway;
        using Vendor;

        [assembly: MapperDefaults(Accessibility = MapperAccessibility.Internal)]
        [assembly: MapsTo(typeof(Amount), typeof(AmountReply), Direction = MapDirection.To, ToMethod = "ToReply", Namespace = "App.Mapping")]
        [assembly: MapsTo(typeof(Store), typeof(StoreReply), Direction = MapDirection.To, ToMethod = "ToReply", Namespace = "App.Mapping")]
        [assembly: MapsTo(typeof(Store), typeof(StoreRow), Accessibility = MapperAccessibility.Public)]
        [assembly: MapsTo(typeof(Store), typeof(StoreName), Direction = MapDirection.To)]

        namespace Vendor
        {
            public class Amount
            {
                public decimal? Quantity { get; set; }
                public string Unit { get; set; } = "";
            }

            public class Store
            {
                public string Name { get; set; } = "";
                public List<Amount> Stock { get; set; } = new();
            }

            public record AmountReply(decimal? Quantity, string Unit);

            public record StoreReply(string Name, IReadOnlyList<AmountReply> Stock);

            public class StoreRow
            {
                public string Name { get; set; } = "";
                public List<Amount> Stock { get; set; } = new();
            }

            public class StoreName
            {
                public string Name { get; set; } = "";
                public List<Amount> Stock { get; set; } = new();
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var store = new Store { Name = "Corner", Stock = { new Amount { Quantity = 2, Unit = "kg" } } };
                var reply = store.ToReply();
                if (reply.Name != "Corner" || reply.Stock.Single() != new AmountReply(2, "kg")) return "reply values lost";
                if (store.ToStoreRow().ToStore().Name != "Corner" || store.ToStoreName().Name != "Corner") return "row values lost";

                var types = typeof(Check).Assembly.GetTypes();
                var amount = types.Single(t => t.Name == "AmountMapping");
                if (amount.IsPublic || amount.Namespace != "App.Mapping") return "AmountMapping isn't internal in App.Mapping";
                if (types.Single(t => t.FullName == "App.Mapping.StoreMapping").IsPublic) return "App.Mapping.StoreMapping is public";

                var mixed = types.Single(t => t.FullName == "Vendor.StoreMapping");
                var visible = mixed.GetMethods(BindingFlags.Public | BindingFlags.Static).Select(m => m.Name).Distinct();
                var names = string.Join(",", visible.OrderBy(n => n, System.StringComparer.Ordinal));
                return mixed.IsPublic && names == "ProjectToStore,ProjectToStoreRow,ToStore,ToStoreList,ToStoreRow,ToStoreRowList" ? "ok" : names;
            }
        }
        """;
}
