using System.Collections.Generic;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Composition;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Castaway.CodeFixes;

/// <summary>
/// CAST016: adds the missing member to the enum mapped to, so every value has a member of the same name. Offered
/// only when that enum is declared in source in this solution.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(AddEnumMemberFix))]
[Shared]
public sealed class AddEnumMemberFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create("CAST016");

    /// <summary>None: fixes that add members to the same enum would insert at the same place and conflict.</summary>
    public override FixAllProvider? GetFixAllProvider() => null;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        foreach (var diagnostic in context.Diagnostics)
        {
            if (Find.Name(diagnostic) is { } name
                && await Find.Type<EnumDeclarationSyntax>(context.Document, diagnostic, context.CancellationToken).ConfigureAwait(false) is { } target
                && target.Symbol.GetMembers(name).IsEmpty)
            {
                context.RegisterCodeFix(
                    CodeAction.Create($"Add {name} to {target.Symbol.Name}", ct => AddAsync(target, name, ct), nameof(AddEnumMemberFix)),
                    diagnostic);
            }
        }
    }

    private static async Task<Solution> AddAsync(Target<EnumDeclarationSyntax> target, string name, CancellationToken cancellationToken)
    {
        var root = await target.Document.GetSyntaxRootAsync(cancellationToken).ConfigureAwait(false);
        var declaration = target.Declaration;
        var members = declaration.Members;
        var member = SyntaxFactory.EnumMemberDeclaration(Find.Identifier(name));
        if (members.Count == 0)
        {
            return target.With(root!, declaration.AddMembers(member));
        }

        if (ExplicitValue(target.Symbol) is { } value)
        {
            member = member.WithEqualsValue(SyntaxFactory.EqualsValueClause(
                SyntaxFactory.LiteralExpression(SyntaxKind.NumericLiteralExpression, SyntaxFactory.Literal(value.ToString(CultureInfo.InvariantCulture), value))));
        }

        // Laid out like the members already there: on its own line when they are, with a trailing comma when they have one.
        var items = new List<SyntaxNodeOrToken>(members.GetWithSeparators());
        member = member.WithLeadingTrivia(Layout.Indentation(members[0].GetFirstToken()));
        if (members.SeparatorCount == members.Count)
        {
            var comma = members.GetSeparator(members.Count - 1);
            items.Add(member);
            items.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(Layout.LineBreakOf(comma.TrailingTrivia)));
        }
        else
        {
            var last = members[members.Count - 1];
            var lineBreak = Layout.LineBreakOf(last.GetTrailingTrivia());
            items[items.Count - 1] = last.WithoutTrailingTrivia();
            items.Add(SyntaxFactory.Token(SyntaxKind.CommaToken).WithTrailingTrivia(last.GetTrailingTrivia()));
            items.Add(member.WithTrailingTrivia(lineBreak));
        }

        return target.With(root!, declaration.WithMembers(SyntaxFactory.SeparatedList<EnumMemberDeclarationSyntax>(items)));
    }

    /// <summary>
    /// Null when the value a new last member gets (the last one's plus one) isn't taken; otherwise one past the
    /// largest, so the new member isn't another name for one already there.
    /// </summary>
    private static decimal? ExplicitValue(INamedTypeSymbol type)
    {
        var values = new List<decimal>();
        foreach (var member in type.GetMembers())
        {
            if (member is IFieldSymbol { HasConstantValue: true, ConstantValue: { } constant })
            {
                values.Add(System.Convert.ToDecimal(constant, CultureInfo.InvariantCulture));
            }
        }

        return values.Count == 0 || !values.Contains(values[values.Count - 1] + 1) ? null : values.Max() + 1;
    }
}
