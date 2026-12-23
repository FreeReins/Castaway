using System.Collections.Immutable;
using System.Composition;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.CodeFixes;

/// <summary>CAST029: removes <c>required</c> from the property the mapping leaves out.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(RemoveRequiredFix))]
[Shared]
public sealed class RemoveRequiredFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("CAST029");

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
                && property.Modifiers.IndexOf(SyntaxKind.RequiredKeyword) is var index and >= 0)
            {
                context.RegisterCodeFix(
                    CodeAction.Create(
                        $"Remove required from {property.Identifier.ValueText}",
                        _ => Task.FromResult(document.WithSyntaxRoot(root.ReplaceNode(property, Remove(property, index)))),
                        nameof(RemoveRequiredFix)),
                    diagnostic);
            }
        }
    }

    private static PropertyDeclarationSyntax Remove(PropertyDeclarationSyntax property, int index)
    {
        var required = property.Modifiers[index];
        if (index == 0)
        {
            // It started the line, so what came before it (the indentation, a comment) goes to the next token.
            var next = required.GetNextToken();
            property = property.ReplaceToken(next, next.WithLeadingTrivia(required.LeadingTrivia));
        }

        return property.WithModifiers(property.Modifiers.RemoveAt(index));
    }
}
