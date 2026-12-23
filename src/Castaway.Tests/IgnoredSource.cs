namespace Castaway.Tests;

/// <summary>
/// <c>Ignore</c> on <c>[MapsTo]</c>: secrets and bookkeeping left out of a response record, a property only the target
/// has, one both types have, one flattening would read, and the same on a class.
/// Kept apart from <see cref="Sources"/>, which refers to it as
/// <c>Sources.Ignored</c>.
/// </summary>
internal static class IgnoredSource
{
    public const string Text = """
        using System.Collections.Generic;
        using Castaway;
        using Vendor;

        [assembly: MapsTo(typeof(Account), typeof(AccountReply), Direction = MapDirection.To, Ignore = new[] { nameof(Account.PasswordHash), nameof(Account.Owner) })]
        [assembly: MapsTo(typeof(Account), typeof(AccountRow), Ignore = new[] { nameof(Account.Aliases), nameof(AccountRow.Version), nameof(Account.PasswordHash), "Owner", "OwnerName" })]

        namespace Vendor
        {
            public class Account
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string PasswordHash { get; set; } = "";
                public List<string> Aliases { get; set; } = new();
                public Person Owner { get; set; } = new();
            }

            public class Person
            {
                public string Name { get; set; } = "";
            }

            public record AccountReply(int Id, string Name, IReadOnlyList<string>? Aliases);

            public class AccountRow
            {
                public int Id { get; set; }
                public string Name { get; set; } = "";
                public string PasswordHash { get; set; } = "kept";
                public string OwnerName { get; set; } = "kept";
                public int Version { get; set; }
            }

            [MapsTo(typeof(NoteDto), Ignore = new[] { nameof(Draft) })]
            public class Note
            {
                public string Text { get; set; } = "";
                public bool Draft { get; set; }
            }

            public class NoteDto
            {
                public string Text { get; set; } = "";
            }
        }

        public static class Check
        {
            public static string Run()
            {
                var account = new Account { Id = 3, Name = "Ann", PasswordHash = "secret", Aliases = { "a" }, Owner = new Person { Name = "Bo" } };
                var reply = account.ToAccountReply();
                if (reply.Id != 3 || reply.Name != "Ann" || reply.Aliases![0] != "a") return "reply values lost";

                var row = account.ToAccountRow();
                if (row.Name != "Ann" || row.PasswordHash != "kept" || row.OwnerName != "kept" || row.Version != 0) return "ignored values copied";

                new AccountRow { Id = 4, Name = "Cy" }.ToAccount(account);
                if (account.Id != 4 || account.Name != "Cy" || account.PasswordHash != "secret" || account.Aliases.Count != 1) return "update touched ignored values";

                return new Note { Text = "hi", Draft = true }.ToNoteDto().ToNote() is { Text: "hi", Draft: false } ? "ok" : "note values wrong";
            }
        }
        """;
}
