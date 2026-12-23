using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Simplification;

namespace Castaway.CodeFixes;

/// <summary>CAST001: marks the property with no match <c>[MapIgnore]</c>.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(MapIgnoreFix))]
[Shared]
public sealed class MapIgnoreFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("CAST001");

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        if (await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false) is not { } root
            || await document.Project.GetCompilationAsync(context.CancellationToken).ConfigureAwait(false) is not { } compilation
            || compilation.GetTypeByMetadataName("Castaway.MapIgnoreAttribute") is not { } mapIgnore)
        {
            return;
        }

        // Written from the symbol, so the editor adds using Castaway; when the file has none, and shortens the name.
        var name = (NameSyntax)SyntaxGenerator.GetGenerator(document).TypeExpression(mapIgnore)
            .WithAdditionalAnnotations(Simplifier.AddImportsAnnotation);

        foreach (var diagnostic in context.Diagnostics)
        {
            // A positional record's parameter can't be ignored (CAST014), so only a declared property is marked.
            if (Find.Declaration(root, diagnostic) is PropertyDeclarationSyntax property)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        $"Mark {property.Identifier.ValueText} [MapIgnore]",
                        _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(property, Mark(property, name, Layout.EndOfLine(root))))),
                        nameof(MapIgnoreFix)),
                    diagnostic);
            }
        }
    }

    /// <summary>The property with <c>[MapIgnore]</c> on a line of its own above its other attributes.</summary>
    private static PropertyDeclarationSyntax Mark(PropertyDeclarationSyntax property, NameSyntax name, SyntaxTrivia endOfLine)
    {
        var first = property.GetFirstToken();
        var attribute = SyntaxFactory.AttributeList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Attribute(name)))
            .WithLeadingTrivia(first.LeadingTrivia)
            .WithTrailingTrivia(endOfLine);
        var updated = property.ReplaceToken(first, first.WithLeadingTrivia(Layout.Indentation(first)));
        return updated.WithAttributeLists(updated.AttributeLists.Insert(0, attribute));
    }
}
