using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Makes a typed array of the description a span: it has its own start and length, so the parameters that say
/// them are left out, and so is an overload that takes a list of the same.</summary>
public sealed class SpanParametersPass : PreGeneratorPass
{
    private const int PlaceInArray = 2;

    public SpanParametersPass() => Options.VisitClasses = true;

    public override bool VisitClass(Class @class)
    {
        foreach (var overloads in @class.Methods.GroupBy(method => method.OriginalName))
        {
            var inPlace = overloads.Where(method => method.Parameters.Any(IsWords)).ToList();
            if (inPlace.Count == 0) continue;

            foreach (var method in overloads.Except(inPlace)) @class.RemoveMethod(method);
        }

        foreach (var method in @class.Methods) RemovePlaces(method.Parameters);
        return true;
    }

    private static bool IsWords(Parameter parameter) => parameter.Type.GetKind() == WebTypeKind.Words;

    private static void RemovePlaces(List<Parameter> parameters)
    {
        for (var i = 0; i < parameters.Count; i++)
        {
            if (IsWords(parameters[i]))
            {
                parameters[i].Name = parameters[i].Name.Replace("Data", "");
                parameters.RemoveRange(i + 1, PlaceInArray);
            }
            else if (parameters[i].Type.GetKind() == WebTypeKind.Bytes)
            {
                while (i + 1 < parameters.Count && parameters[i + 1].IsOptional) parameters.RemoveAt(i + 1);
            }
        }
    }
}
