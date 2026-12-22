using Adamantium.WebGpu.Generator.Types;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Leaves out the parameters and overloads that a span, with a start and length of its own, spares.</summary>
public sealed class SpanParametersPass : PreGeneratorPass
{
    private static readonly HashSet<string> PlacesInBytes = ["dataOffset", "dataSize", "size"];

    public SpanParametersPass() => Options.VisitClasses = true;

    public override bool VisitClass(Class @class)
    {
        foreach (var overloads in @class.Methods.GroupBy(method => method.OriginalName))
        {
            var places = overloads.Select(method => method.Parameters.FindIndex(IsWords)).Where(at => at >= 0).ToList();
            foreach (var method in overloads.Where(method => places.Any(at => IsListAt(method, at))))
            {
                @class.RemoveMethod(method);
            }
        }

        foreach (var method in @class.Methods) RemovePlaces(method.Parameters);
        return true;
    }

    private static bool IsWords(Parameter parameter) => parameter.Type.GetKind() == WebTypeKind.Words;

    private static bool IsListAt(Method method, int at) =>
        at < method.Parameters.Count && method.Parameters[at].Type.GetKind() == WebTypeKind.List;

    private static void RemovePlaces(List<Parameter> parameters)
    {
        foreach (var words in parameters.Where(IsWords).ToList())
        {
            parameters.RemoveAll(item => item.OriginalName == words.OriginalName + "Start" ||
                                         item.OriginalName == words.OriginalName + "Length");
            words.Name = words.Name.Replace("Data", "");
        }

        var bytes = parameters.FindIndex(item => item.Type.GetKind() == WebTypeKind.Bytes);
        if (bytes < 0) return;

        while (bytes + 1 < parameters.Count && parameters[bytes + 1].IsOptional &&
               PlacesInBytes.Contains(parameters[bytes + 1].OriginalName))
        {
            parameters.RemoveAt(bytes + 1);
        }
    }
}
