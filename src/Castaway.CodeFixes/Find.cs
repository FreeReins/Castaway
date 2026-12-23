using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.CodeFixes;

/// <summary>Finds the code a Castaway diagnostic is about.</summary>
internal static class Find
{
    /// <summary>Key of the documentation ID of the type to add a member to (FixHint in the generator).</summary>
    public const string TypeKey = "CastawayType";

    /// <summary>Key of the name of the member to add (FixHint in the generator).</summary>
    public const string NameKey = "CastawayName";

    /// <summary>
    /// The property, or positional record parameter, whose name the diagnostic points at; null when it points at
    /// anything else, such as the attribute of a mapping whose property isn't in source.
    /// </summary>
    public static SyntaxNode? Declaration(SyntaxNode root, Diagnostic diagnostic)
    {
        var span = diagnostic.Location.SourceSpan;
        var token = root.FindToken(span.Start);
        if (token.Span != span)
        {
            return null;
        }

        return token.Parent switch
        {
            PropertyDeclarationSyntax property when property.Identifier == token => property,
            ParameterSyntax parameter when parameter.Identifier == token => parameter,
            _ => null,
        };
    }

    /// <summary>The name the diagnostic says to add, or null when it gives none.</summary>
    public static string? Name(Diagnostic diagnostic) =>
        diagnostic.Properties.TryGetValue(NameKey, out var name) && SyntaxFacts.IsValidIdentifier(name) ? name : null;

    /// <summary>The identifier for <paramref name="name"/>, with an @ when it's a keyword, such as @class.</summary>
    public static SyntaxToken Identifier(string name) =>
        SyntaxFacts.GetKeywordKind(name) == SyntaxKind.None
            ? SyntaxFactory.Identifier(name)
            : SyntaxFactory.ParseToken("@" + name);

    /// <summary>
    /// The type the diagnostic says to add a member to, and its first declaration of kind <typeparamref name="T"/>
    /// in this solution; null when it gives no type, or the type isn't in source here.
    /// </summary>
    public static async Task<Target<T>?> Type<T>(Document document, Diagnostic diagnostic, CancellationToken cancellationToken)
        where T : BaseTypeDeclarationSyntax
    {
        if (!diagnostic.Properties.TryGetValue(TypeKey, out var id) || id is null
            || await document.Project.GetCompilationAsync(cancellationToken).ConfigureAwait(false) is not { } compilation
            || DocumentationCommentId.GetFirstSymbolForDeclarationId(id, compilation) is not INamedTypeSymbol symbol)
        {
            return null;
        }

        foreach (var reference in symbol.DeclaringSyntaxReferences)
        {
            if (document.Project.Solution.GetDocument(reference.SyntaxTree) is { } owner
                && await reference.GetSyntaxAsync(cancellationToken).ConfigureAwait(false) is T node)
            {
                return new Target<T>(owner, node, symbol);
            }
        }

        return null;
    }
}
