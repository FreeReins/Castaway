using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.Tests;

/// <summary><c>PreserveReferences</c>: cycles that can't be created, keyed collections that share, and old language versions.</summary>
public class PreserveReferencesTests
{
    [Test]
    public async Task A_cycle_through_a_constructor_says_what_to_do_and_a_tree_still_maps()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System;
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(NodeDto), Direction = MapDirection.To, PreserveReferences = true)]
            public class Node
            {
                public string Name { get; set; } = "";
                public List<Node> Children { get; set; } = new();
            }

            public record NodeDto(string Name, IReadOnlyList<NodeDto> Children);

            public static class Check
            {
                public static string Run()
                {
                    var leaf = new Node { Name = "leaf" };
                    var tree = new Node { Name = "root", Children = { leaf, leaf } }.ToNodeDto();
                    if (tree.Children.Count != 2 || !ReferenceEquals(tree.Children[0], tree.Children[1])) return "tree wrong";

                    leaf.Children.Add(leaf);
                    try
                    {
                        leaf.ToNodeDto();
                        return "cycle not reported";
                    }
                    catch (InvalidOperationException e)
                    {
                        return e.Message == "A Node refers back to itself through a value NodeDto needs while it's created: a constructor parameter, or an init or required property. Give that property a set accessor, so it can be filled afterwards."
                            ? "ok" : e.Message;
                    }
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Updating_keyed_rows_replaces_one_that_another_source_already_took()
    {
        await Assert.That(GeneratorHarness.RunCheck("""
            using System.Collections.Generic;
            using System.Linq;
            using Castaway;

            [MapsTo(typeof(ShelfDto), PreserveReferences = true)]
            public class Shelf
            {
                public Book? Best { get; set; }
                public List<Book> Books { get; set; } = new();
                public HashSet<Book> Lent { get; set; } = new();

                [MapOrderBy(nameof(Book.Id))]
                public List<Book> Sorted { get; set; } = new();
                public List<Page> Pages { get; set; } = new();
            }

            [MapsTo(typeof(BookDto))]
            public class Book
            {
                public int Id { get; set; }
                public string Title { get; set; } = "";
            }

            [MapsTo(typeof(PageDto))]
            public class Page
            {
                public string Text { get; set; } = "";
            }

            public class ShelfDto
            {
                public BookDto? Best { get; set; }
                public List<BookDto> Books { get; set; } = new();
                public ICollection<BookDto> Lent { get; set; } = new List<BookDto>();
                public List<BookDto> Sorted { get; set; } = new();
                public List<PageDto> Pages { get; set; } = new();
            }

            public class BookDto
            {
                public int Id { get; set; }
                public string Title { get; set; } = "";
            }

            public class PageDto
            {
                public string Text { get; set; } = "";
            }

            public static class Check
            {
                public static string Run()
                {
                    var one = new Book { Id = 1, Title = "one" };
                    var two = new Book { Id = 2, Title = "two" };
                    var page = new Page { Text = "a" };
                    var shelf = new Shelf { Best = one, Books = { two, one }, Lent = { one }, Sorted = { two, one }, Pages = { page, page } };
                    var dto = new ShelfDto { Best = new BookDto { Id = 1 }, Pages = { new PageDto(), new PageDto() } };
                    dto.Books.AddRange(new[] { new BookDto { Id = 1 }, new BookDto { Id = 2 } });
                    dto.Sorted.Add(new BookDto { Id = 2 });
                    dto.Lent.Add(new BookDto { Id = 1 });
                    var (best, second) = (dto.Best, dto.Books[1]);
                    shelf.ToShelfDto(dto);
                    if (dto.Best != best || best.Title != "one") return "best replaced";
                    if (dto.Books.Count != 2 || !dto.Books.Contains(best) || !dto.Books.Contains(second) || second.Title != "two") return "books not shared";
                    if (dto.Lent.Single() != best) return "lent not shared";
                    if (dto.Sorted.Count != 2 || dto.Sorted[0] != best || dto.Sorted[1] != second) return "sorted not shared in order";
                    return dto.Pages.Count == 2 && dto.Pages[0] == dto.Pages[1] && dto.Pages[0].Text == "a" ? "ok" : "pages not shared";
                }
            }
            """)).IsEqualTo("ok");
    }

    [Test]
    public async Task Leaves_projections_as_they_are()
    {
        const string types = """
            public class A { public int Id { get; set; } }

            public class B { public int Id { get; set; } }
            """;
        var plain = GeneratorHarness.Run("[assembly: Castaway.MapsTo(typeof(A), typeof(B))]\n" + types).MappingText;
        var shared = GeneratorHarness.Run("[assembly: Castaway.MapsTo(typeof(A), typeof(B), PreserveReferences = true)]\n" + types).MappingText;
        static string Projection(string text) => text.Substring(text.IndexOf("Projection1 =", StringComparison.Ordinal), 120);
        await Assert.That(Projection(shared)).IsEqualTo(Projection(plain));
    }

    [Test]
    public async Task Shares_with_csharp_7_3_for_netstandard2_0()
    {
        var run = GeneratorHarness.Run(
            """
            using System.Collections.Generic;
            using Castaway;

            [MapsTo(typeof(B), PreserveReferences = true)]
            public class A
            {
                public int Id { get; set; }
                public A Next { get; set; }
                public List<A> All { get; set; }
            }

            public class B
            {
                public int Id { get; set; }
                public B Next { get; set; }
                public List<B> All { get; set; }
            }
            """,
            LanguageVersion.CSharp7_3,
            netStandard: true);
        await Assert.That(run.GeneratorDiagnostics).IsEmpty();
        await Assert.That(run.CompileDiagnostics).IsEmpty();
        await Assert.That(run.MappingText).DoesNotContain("object?");
    }
}
