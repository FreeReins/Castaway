using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.CodeFixes;

/// <summary>A type a fix adds a member to: the document and declaration to change, and the type's symbol.</summary>
internal sealed class Target<T>
    where T : BaseTypeDeclarationSyntax
{
    public Target(Document document, T declaration, INamedTypeSymbol symbol)
    {
        Document = document;
        Declaration = declaration;
        Symbol = symbol;
    }

    public Document Document { get; }

    public T Declaration { get; }

    public INamedTypeSymbol Symbol { get; }

    /// <summary>The solution with the declaration replaced by <paramref name="updated"/>.</summary>
    public Solution With(SyntaxNode root, T updated) =>
        Document.Project.Solution.WithDocumentSyntaxRoot(Document.Id, root.ReplaceNode(Declaration, updated));
}
