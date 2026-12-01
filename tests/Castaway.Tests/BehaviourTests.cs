namespace Castaway.Tests;

/// <summary>
/// Compiles each feature with its generated code, loads it, and runs its round trip: values survive both ways and
/// collections are copies, never the same instance.
/// </summary>
public class BehaviourTests
{
    [Test]
    [Arguments(nameof(Sources.SameNames))]
    [Arguments(nameof(Sources.Names))]
    [Arguments(nameof(Sources.Collections))]
    [Arguments(nameof(Sources.Nested))]
    [Arguments(nameof(Sources.Attributes))]
    [Arguments(nameof(Sources.Shapes))]
    public async Task Round_trips(string name)
    {
        var source = (string)typeof(Sources).GetField(name)!.GetValue(null)!;
        await Assert.That(GeneratorHarness.RunCheck(source)).IsEqualTo("ok");
    }
}
