using System.Reflection;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Castaway.Tests;

/// <summary>Gives a workspace the generator already loaded in the tests, so it runs as it does in an editor.</summary>
internal sealed class LoadedAnalyzer : IAnalyzerAssemblyLoader
{
    public static readonly AnalyzerFileReference Reference =
        new(typeof(MapperGenerator).Assembly.Location, new LoadedAnalyzer());

    public void AddDependencyLocation(string fullPath)
    {
    }

    public Assembly LoadFromPath(string fullPath) => typeof(MapperGenerator).Assembly;
}
