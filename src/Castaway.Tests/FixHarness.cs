using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

namespace Castaway.Tests;

/// <summary>
/// Puts source files in a workspace that runs the generator, as an editor does, then offers or applies a quick fix
/// for one of the generator's diagnostics.
/// </summary>
internal static class FixHarness
{
    /// <summary>The titles of the fixes <paramref name="provider"/> offers for the first diagnostic with <paramref name="id"/>.</summary>
    public static async Task<string[]> Titles(CodeFixProvider provider, string id, params string[] files)
    {
        var (_, actions) = await Offer(provider, id, files);
        return [.. actions.Select(a => a.Title)];
    }

    /// <summary>
    /// Applies the fix titled <paramref name="title"/>, and returns every file after it, in order, with the
    /// generator's diagnostics on the fixed code.
    /// </summary>
    public static async Task<(string[] Files, string[] Remaining)> Apply(CodeFixProvider provider, string id, string title, params string[] files)
    {
        var (project, actions) = await Offer(provider, id, files);
        var action = actions.SingleOrDefault(a => a.Title == title)
            ?? throw new InvalidOperationException($"No fix titled \"{title}\". Offered: {string.Join(", ", actions.Select(a => a.Title))}");
        var operation = (await action.GetOperationsAsync(CancellationToken.None)).OfType<ApplyChangesOperation>().Single();
        var fixedProject = operation.ChangedSolution.GetProject(project.Id)!;
        var texts = new List<string>();
        foreach (var document in fixedProject.Documents.OrderBy(d => d.Name, StringComparer.Ordinal))
        {
            texts.Add((await document.GetTextAsync()).ToString());
        }

        var remaining = await Diagnose(fixedProject);
        return ([.. texts], [.. remaining.Select(d => d.Id + ": " + d.GetMessage())]);
    }

    private static async Task<(Project Project, List<CodeAction> Actions)> Offer(CodeFixProvider provider, string id, string[] files)
    {
        var project = Project(files);
        var diagnostic = (await Diagnose(project)).FirstOrDefault(d => d.Id == id)
            ?? throw new InvalidOperationException($"The generator reported no {id}.");
        var document = project.Documents.Single(d => d.FilePath == diagnostic.Location.GetLineSpan().Path);
        var actions = new List<CodeAction>();
        var context = new CodeFixContext(document, diagnostic, (action, _) => actions.Add(action), CancellationToken.None);
        await provider.RegisterCodeFixesAsync(context);
        return (project, actions);
    }

    /// <summary>The generator's diagnostics for the project's files, which a workspace doesn't make public.</summary>
    private static async Task<ImmutableArray<Diagnostic>> Diagnose(Project project)
    {
        var trees = new List<SyntaxTree>();
        foreach (var document in project.Documents)
        {
            trees.Add((await document.GetSyntaxTreeAsync())!);
        }

        var compilation = CSharpCompilation.Create(
            "Fixed", trees, GeneratorHarness.NetReferences, (CSharpCompilationOptions)project.CompilationOptions!);
        GeneratorHarness.Driver().RunGeneratorsAndUpdateCompilation(compilation, out _, out var diagnostics);
        return diagnostics;
    }

    /// <summary>A project with one document per file, named File0.cs, File1.cs and so on.</summary>
    private static Project Project(string[] files)
    {
        var workspace = new AdhocWorkspace();
        var id = ProjectId.CreateNewId();
        var solution = workspace.CurrentSolution.AddProject(ProjectInfo.Create(
            id,
            VersionStamp.Create(),
            "Test",
            "Test",
            LanguageNames.CSharp,
            compilationOptions: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable),
            parseOptions: new CSharpParseOptions(LanguageVersion.Latest),
            metadataReferences: GeneratorHarness.NetReferences,
            analyzerReferences: [LoadedAnalyzer.Reference]));
        for (var i = 0; i < files.Length; i++)
        {
            var name = $"File{i}.cs";
            solution = solution.AddDocument(DocumentId.CreateNewId(id), name, SourceText.From(files[i]), filePath: name);
        }

        return solution.GetProject(id)!;
    }
}
