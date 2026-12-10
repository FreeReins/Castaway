namespace Castaway.Tests;

/// <summary>
/// Built-in conversions: values to text and back with the invariant culture, <c>DateTime</c> to <c>DateOnly</c> and
/// <c>TimeSpan</c> to <c>TimeOnly</c>, nullable, in collections, flattened, in update methods and in projections.
/// Kept apart from <see cref="Sources"/>, which refers to it as <c>Sources.Conversions</c>.
/// </summary>
internal static class ConversionSource
{
    public const string Text = """
        using System;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Linq;
        using Castaway;
        using Shop;

        namespace Shop
        {
            [MapsTo(typeof(EventDto))]
            public class Event
            {
                public int Count { get; set; }
                public long? Total { get; set; }
                public decimal Price { get; set; }
                public double Ratio { get; set; }
                public float Scale { get; set; }
                public bool Active { get; set; }
                public char Grade { get; set; }
                public Guid Id { get; set; }
                public DateTime At { get; set; }
                public DateTimeOffset Stamp { get; set; }
                public TimeSpan Length { get; set; }
                public DateOnly Day { get; set; }
                public TimeOnly Opens { get; set; }
                public DateTime Born { get; set; }
                public DateTime? Ends { get; set; }
                public TimeSpan Slot { get; set; }
                public List<int> Sizes { get; set; } = new List<int>();
                public Guid[] Codes { get; set; } = new Guid[0];
                public Venue Venue { get; set; } = new Venue();
            }

            public class EventDto
            {
                public string Count { get; set; } = "";
                public string? Total { get; set; }
                public string Price { get; set; } = "";
                public string Ratio { get; set; } = "";
                public string Scale { get; set; } = "";
                public string Active { get; set; } = "";
                public string Grade { get; set; } = "";
                public string Id { get; set; } = "";
                public string At { get; set; } = "";
                public string Stamp { get; set; } = "";
                public string Length { get; set; } = "";
                public string Day { get; set; } = "";
                public string Opens { get; set; } = "";
                public DateOnly Born { get; set; }
                public DateOnly? Ends { get; set; }
                public TimeOnly Slot { get; set; }
                public string[] Sizes { get; set; } = new string[0];
                public List<string> Codes { get; set; } = new List<string>();
                public Venue Venue { get; set; } = new Venue();
            }

            public class Venue
            {
                public int Seats { get; set; }
            }

            [MapsTo(typeof(Summary), Direction = MapDirection.To)]
            public class Booking
            {
                public Event Event { get; set; } = new Event();
            }

            public record Summary(string EventPrice, string EventVenueSeats);
        }

        public static class Check
        {
            public static string Run()
            {
                // A culture that writes 1,5 for 1.5: the text must not depend on it.
                var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
                culture.NumberFormat.NumberDecimalSeparator = ",";
                culture.NumberFormat.NumberGroupSeparator = ".";
                culture.DateTimeFormat.DateSeparator = ".";
                var previous = CultureInfo.CurrentCulture;
                CultureInfo.CurrentCulture = culture;
                try
                {
                    return Map();
                }
                finally
                {
                    CultureInfo.CurrentCulture = previous;
                }
            }

            private static string Map()
            {
                var item = new Shop.Event
                {
                    Count = -42,
                    Total = 9000000000,
                    Price = 12.50m,
                    Ratio = 0.1 + 0.2,
                    Scale = 1.1f,
                    Active = true,
                    Grade = 'A',
                    Id = new Guid("0f8fad5b-d9cb-469f-a165-70867728950e"),
                    At = new DateTime(2026, 12, 10, 16, 27, 16, 123, DateTimeKind.Utc),
                    Stamp = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.FromHours(-6)),
                    Length = new TimeSpan(1, 2, 3, 4, 5),
                    Day = new DateOnly(2026, 2, 28),
                    Opens = new TimeOnly(8, 30),
                    Born = new DateTime(1990, 5, 17, 23, 59, 0),
                    Ends = new DateTime(2027, 1, 1),
                    Slot = new TimeSpan(14, 15, 0),
                    Sizes = new List<int> { 1, 2000 },
                    Codes = new[] { Guid.Empty },
                };
                var dto = item.ToEventDto();
                if (dto.Count != "-42" || dto.Total != "9000000000" || dto.Price != "12.50" || dto.Ratio != "0.30000000000000004" || dto.Scale != "1.1") return "numbers lost: " + dto.Price + " " + dto.Ratio + " " + dto.Scale;
                if (dto.Active != "True" || dto.Grade != "A" || dto.Id != "0f8fad5b-d9cb-469f-a165-70867728950e") return "plain values lost";
                if (dto.At != "2026-12-10T16:27:16.1230000Z" || dto.Stamp != "2026-12-10T09:00:00.0000000-06:00") return "dates lost: " + dto.At + " " + dto.Stamp;
                if (dto.Length != "1.02:03:04.0050000" || dto.Day != "2026-02-28" || dto.Opens != "08:30:00.0000000") return "times lost: " + dto.Length + " " + dto.Day + " " + dto.Opens;
                if (dto.Born != new DateOnly(1990, 5, 17) || dto.Ends != new DateOnly(2027, 1, 1) || dto.Slot != new TimeOnly(14, 15)) return "date parts lost";
                if (string.Join("|", dto.Sizes) != "1|2000" || dto.Codes[0] != "00000000-0000-0000-0000-000000000000") return "collections lost";

                var back = dto.ToEvent();
                if (back.Count != item.Count || back.Total != item.Total || back.Price != item.Price || back.Ratio != item.Ratio || back.Scale != item.Scale) return "numbers not parsed";
                if (back.Active != item.Active || back.Grade != item.Grade || back.Id != item.Id) return "plain values not parsed";
                if (back.At != item.At || back.At.Kind != DateTimeKind.Utc || back.Stamp != item.Stamp || back.Stamp.Offset != item.Stamp.Offset) return "dates not parsed";
                if (back.Length != item.Length || back.Day != item.Day || back.Opens != item.Opens) return "times not parsed";
                if (back.Born != new DateTime(1990, 5, 17) || back.Ends != new DateTime(2027, 1, 1) || back.Slot != item.Slot) return "date parts not converted back";
                if (back.Sizes[1] != 2000 || back.Codes[0] != Guid.Empty) return "collections not parsed";

                var empty = new Shop.Event().ToEventDto();
                if (empty.Total != null || empty.Ends != null) return "null not passed on";
                if (empty.ToEvent().Total != null) return "null text not passed on";
                if (!Throws<FormatException>(() => new Shop.EventDto { Count = "many" }.ToEvent())) return "bad text not rejected";

                var target = new Shop.Event();
                dto.ToEvent(target);
                if (target.Price != item.Price || target.Born != back.Born || target.Sizes[0] != 1) return "update lost";

                var projected = new[] { item }.AsQueryable().ProjectToEventDto().Single();
                if (projected.Price != dto.Price || projected.Total != dto.Total || projected.At != dto.At || projected.Ends != dto.Ends || string.Join("|", projected.Sizes) != "1|2000") return "projection lost";
                var unprojected = new[] { dto }.AsQueryable().ProjectToEvent().Single();
                if (unprojected.Ratio != item.Ratio || unprojected.Born != back.Born || unprojected.Codes[0] != Guid.Empty) return "projection back lost";

                var summary = new Shop.Booking { Event = new Shop.Event { Price = 0.5m, Venue = new Shop.Venue { Seats = 1200 } } }.ToSummary();
                return summary.EventPrice == "0.5" && summary.EventVenueSeats == "1200" ? "ok" : "flattened value lost";
            }

            private static bool Throws<T>(Action action) where T : Exception
            {
                try
                {
                    action();
                    return false;
                }
                catch (T)
                {
                    return true;
                }
            }
        }
        """;
}
