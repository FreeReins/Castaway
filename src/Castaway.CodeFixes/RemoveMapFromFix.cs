using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Castaway.CodeFixes;

/// <summary>CAST002: removes the <c>[MapFrom]</c> that names a missing property.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RemoveMapFromFix))]
[Shared]
public sealed class RemoveMapFromFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("CAST002");

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        if (await document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false) is not { } root)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            if (Find.Declaration(root, diagnostic) is PropertyDeclarationSyntax property
                && property.AttributeLists.SelectMany(l => l.Attributes).FirstOrDefault(IsMapFrom) is { } attribute)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        $"Remove [MapFrom] from {property.Identifier.ValueText}",
                        _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(property, Remove(property, attribute)))),
                        nameof(RemoveMapFromFix)),
                    diagnostic);
            }
        }
    }

    /// <summary>True for <c>[MapFrom]</c>, however it's written. The diagnostic already says the property has one.</summary>
    private static bool IsMapFrom(AttributeSyntax attribute)
    {
        var name = attribute.Name switch
        {
            QualifiedNameSyntax qualified => qualified.Right.Identifier.ValueText,
            AliasQualifiedNameSyntax alias => alias.Name.Identifier.ValueText,
            SimpleNameSyntax simple => simple.Identifier.ValueText,
            _ => string.Empty,
        };
        return name is "MapFrom" or "MapFromAttribute";
    }

    /// <summary>The property without <paramref name="attribute"/>, and without its brackets when it was alone in them.</summary>
    private static PropertyDeclarationSyntax Remove(PropertyDeclarationSyntax property, AttributeSyntax attribute)
    {
        var list = (AttributeListSyntax)attribute.Parent!;
        if (list.Attributes.Count > 1)
        {
            return property.ReplaceNode(list, list.WithAttributes(list.Attributes.Remove(attribute)).WithAdditionalAnnotations(Formatter.Annotation));
        }

        var index = property.AttributeLists.IndexOf(list);
        var updated = property.WithAttributeLists(property.AttributeLists.RemoveAt(index));

        // The first line keeps what came before the attribute, such as a comment; later ones go with their line.
        return index == 0 ? updated.WithLeadingTrivia(list.GetLeadingTrivia()) : updated;
    }
}
