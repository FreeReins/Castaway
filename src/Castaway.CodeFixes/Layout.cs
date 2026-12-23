using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Castaway.CodeFixes;

/// <summary>The whitespace of the code a fix changes, so what it adds lines up with what's there.</summary>
internal static class Layout
{
    /// <summary>The line ending the file already uses.</summary>
    public static SyntaxTrivia EndOfLine(SyntaxNode root) =>
        root.DescendantTrivia().FirstOrDefault(t => t.IsKind(SyntaxKind.EndOfLineTrivia)) is var found
            && found.IsKind(SyntaxKind.EndOfLineTrivia)
            ? found
            : SyntaxFactory.ElasticCarriageReturnLineFeed;

    /// <summary>The indentation before <paramref name="token"/>, when it starts a line; empty otherwise.</summary>
    public static SyntaxTriviaList Indentation(SyntaxToken token)
    {
        var leading = token.LeadingTrivia;
        return leading.Count > 0 && leading[leading.Count - 1].IsKind(SyntaxKind.WhitespaceTrivia)
            ? SyntaxFactory.TriviaList(leading[leading.Count - 1])
            : SyntaxFactory.TriviaList();
    }

    /// <summary>
    /// The line ending at the end of <paramref name="trivia"/> when it has one, so a comment there isn't copied;
    /// otherwise the trivia itself, such as the space before a closing brace on the same line.
    /// </summary>
    public static SyntaxTriviaList LineBreakOf(SyntaxTriviaList trivia) =>
        trivia.Any(t => t.IsKind(SyntaxKind.EndOfLineTrivia))
            ? SyntaxFactory.TriviaList(trivia.Last(t => t.IsKind(SyntaxKind.EndOfLineTrivia)))
            : trivia;
}
