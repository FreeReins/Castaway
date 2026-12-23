using System.Collections.Generic;
using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Editing;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;

namespace Castaway.CodeFixes;

/// <summary>
/// CAST001 and CAST014: adds the property with no match to the other type, with the same type, so the two map by
/// name. Offered only when the other type is declared in source in this solution.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddPropertyFix))]
[Shared]
public sealed class AddPropertyFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("CAST001", "CAST014");

    /// <summary>None: fixes that add members to the same type would insert at the same place and conflict.</summary>
    public override FixAllProvider? GetFixAllProvider() => null;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var document = context.Document;
        var cancellationToken = context.CancellationToken;
        if (await document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false) is not { } root
            || await document.GetSemanticModelAsync(cancellationToken).ConfigureAwait(false) is not { } model)
        {
            return;
        }

        foreach (var diagnostic in context.Diagnostics)
        {
            var declaration = Find.Declaration(root, diagnostic);
            var type = declaration switch
            {
                PropertyDeclarationSyntax property => model.GetDeclaredSymbol(property, cancellationToken)?.Type,
                ParameterSyntax parameter => model.GetDeclaredSymbol(parameter, cancellationToken)?.Type,
                _ => null,
            };
            if (type is null || Find.Name(diagnostic) is not { } name
                || await Find.Type<TypeDeclarationSyntax>(document, diagnostic, cancellationToken).ConfigureAwait(false) is not { } target
                || !target.Symbol.GetMembers(name).IsEmpty)
            {
                continue;
            }

            var initializer = (declaration as PropertyDeclarationSyntax)?.Initializer is { } clause
                ? Portable(clause.Value, model, SyntaxGenerator.GetGenerator(document), cancellationToken)
                : null;
            context.RegisterCodeFix(
                CodeAction.Create(
                    $"Add {name} to {target.Symbol.Name}",
                    ct => AddAsync(target, name, type, initializer, ct),
                    nameof(AddPropertyFix)),
                diagnostic);
        }
    }

    private static async Task<Solution> AddAsync(
        Target<TypeDeclarationSyntax> target,
        string name,
        ITypeSymbol type,
        ExpressionSyntax? initializer,
        CancellationToken cancellationToken)
    {
        var root = await target.Document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var typeSyntax = (TypeSyntax)SyntaxGenerator.GetGenerator(target.Document).TypeExpression(type)
            .WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation);
        var property = SyntaxFactory.PropertyDeclaration(typeSyntax, Find.Identifier(name))
            .WithModifiers(SyntaxFactory.TokenList(SyntaxFactory.Token(SyntaxKind.PublicKeyword)))
            .WithAccessorList(SyntaxFactory.AccessorList(SyntaxFactory.List(new[]
            {
                Accessor(SyntaxKind.GetAccessorDeclaration),
                Accessor(SyntaxKind.SetAccessorDeclaration),
            })));
        // The same starting value, such as "" for a string that can't be null, so the new one compiles cleanly. With
        // none to copy, a reference type that can't be null starts as null!, as one set elsewhere (CS8618) would.
        if (initializer is null && type is { IsReferenceType: true, NullableAnnotation: NullableAnnotation.NotAnnotated })
        {
            initializer = SyntaxFactory.PostfixUnaryExpression(
                SyntaxKind.SuppressNullableWarningExpression, SyntaxFactory.LiteralExpression(SyntaxKind.NullLiteralExpression));
        }

        if (initializer is not null)
        {
            property = property.WithInitializer(SyntaxFactory.EqualsValueClause(initializer.WithoutTrivia()))
                .WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));
        }

        return target.With(root!, Insert(target.Declaration, property.WithAdditionalAnnotations(Formatter.Annotation)));
    }

    /// <summary>
    /// <paramref name="value"/> with its types written in full, so it means the same in another type and file; null
    /// when it reads anything but types by name, such as a constant of the type it's in, which the other can't see.
    /// </summary>
    private static ExpressionSyntax? Portable(ExpressionSyntax value, SemanticModel model, SyntaxGenerator generator, CancellationToken cancellationToken)
    {
        // A name after a dot is reached through what's before it, so only the first name of each chain is looked up.
        var names = value.DescendantNodesAndSelf()
            .OfType<SimpleNameSyntax>()
            .Where(n => !(n.Parent is MemberAccessExpressionSyntax access && access.Name == n)
                && !(n.Parent is QualifiedNameSyntax qualified && qualified.Right == n)
                && !(n.Parent is AliasQualifiedNameSyntax alias && alias.Name == n))
            .ToList();
        var types = new Dictionary<SimpleNameSyntax, ITypeSymbol>();
        foreach (var name in names)
        {
            switch (model.GetSymbolInfo(name, cancellationToken).Symbol)
            {
                case ITypeSymbol type:
                    types[name] = type;
                    break;
                case INamespaceSymbol:
                    break;
                default:
                    return null;
            }
        }

        return value.ReplaceNodes(
            types.Keys,
            (original, _) => generator.TypeExpression(types[original])
                .WithAdditionalAnnotations(Simplifier.Annotation, Simplifier.AddImportsAnnotation));
    }

    private static AccessorDeclarationSyntax Accessor(SyntaxKind kind) =>
        SyntaxFactory.AccessorDeclaration(kind).WithSemicolonToken(SyntaxFactory.Token(SyntaxKind.SemicolonToken));

    /// <summary>The type with the property after its last property, or else its last field, or else first.</summary>
    private static TypeDeclarationSyntax Insert(TypeDeclarationSyntax type, PropertyDeclarationSyntax property)
    {
        if (type.OpenBraceToken.IsKind(SyntaxKind.None))
        {
            // A positional record with no body, such as record Point(int X, int Y);, gets one.
            type = type.WithOpenBraceToken(SyntaxFactory.Token(SyntaxKind.OpenBraceToken))
                .WithCloseBraceToken(SyntaxFactory.Token(SyntaxKind.CloseBraceToken).WithTrailingTrivia(type.SemicolonToken.TrailingTrivia))
                .WithSemicolonToken(default)
                .WithAdditionalAnnotations(Formatter.Annotation);
        }

        var members = type.Members;
        var after = members.LastOrDefault(m => m is PropertyDeclarationSyntax) ?? members.LastOrDefault(m => m is FieldDeclarationSyntax);
        return type.WithMembers(members.Insert(after is null ? 0 : members.IndexOf(after) + 1, property));
    }
}
