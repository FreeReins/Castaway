using System.Collections.Generic;
using Castaway.Model;
using Microsoft.CodeAnalysis;

namespace Castaway.Emit;

/// <summary>
/// Reports every problem with one mapping. This runs on the model with locations, apart from the code, so moving a
/// line updates the diagnostics without writing the file again.
/// </summary>
internal static class MappingChecks
{
    public static List<Diagnostic> Run(EmitInput input)
    {
        var model = input.Model;
        var result = new List<Diagnostic>();
        foreach (var diagnostic in model.Diagnostics)
        {
            result.Add(diagnostic.ToDiagnostic());
        }

        if (input.ClashesWith is not null)
        {
            result.Add(Diagnostic.Create(
                Diagnostics.ClassNameClash, model.Location?.ToLocation(), model.ClassName, input.ClashesWith, model.TypeName));
            return result;
        }

        var methods = new MethodTable(input.Methods);
        foreach (var planned in PlannedMethod.For(model, input.Options))
        {
            if (planned.IsDuplicate)
            {
                result.Add(Diagnostic.Create(
                    Diagnostics.DuplicateMethod, planned.Pair.Location?.ToLocation(), model.ClassName, planned.Name, planned.From));
                continue;
            }

            CheckMethods(planned.Members, methods, result);
        }

        return result;
    }

    /// <summary>Reports each member, or part of an object unflattening rebuilds, whose mapping method doesn't exist (CAST005).</summary>
    private static void CheckMethods(EquatableArray<MemberMap> members, MethodTable methods, List<Diagnostic> result)
    {
        foreach (var member in members)
        {
            if (MethodTable.NeedsMethod(member) && methods.Entry(member) is null)
            {
                var labels = member.Labels;
                if (methods.MissingInputs(member) is { } inputs)
                {
                    result.Add(Diagnostic.Create(
                        Diagnostics.NestedNeedsInputs, member.Location?.ToLocation(), labels.Source, labels.Destination, inputs));
                    continue;
                }

                result.Add(Diagnostic.Create(
                    Diagnostics.NoConversion, member.Location?.ToLocation(), labels.Source, labels.SourceType, labels.Destination, labels.DestinationType));
            }

            CheckMethods(member.Parts, methods, result);
        }
    }
}
