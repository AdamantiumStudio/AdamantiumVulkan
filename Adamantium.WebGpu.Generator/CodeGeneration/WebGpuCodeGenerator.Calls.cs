using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Types;

namespace Adamantium.WebGpu.Generator.CodeGeneration;

public sealed partial class WebGpuCodeGenerator
{
    private static readonly HashSet<string> SpentByCall =
        ["RenderPassEncoderEnd", "ComputePassEncoderEnd", "CommandEncoderFinish", "RenderBundleEncoderFinish"];

    private static readonly HashSet<string> FreesMemory = ["BufferDestroy", "TextureDestroy", "QuerySetDestroy"];

    private static readonly HashSet<string> GivesBorrowed = ["CanvasContextGetCurrentTexture"];

    private static int WordsOf(WebParameter parameter) =>
        ((IWebMember)parameter).MayBeAbsent ? 0 : parameter.Type.GetKind() switch
        {
            WebTypeKind.Boolean or WebTypeKind.Int32 or WebTypeKind.UInt32 or WebTypeKind.Single or WebTypeKind.Enum
                or WebTypeKind.Flags or WebTypeKind.Object => 1,
            WebTypeKind.UInt64 or WebTypeKind.Double => 2,
            _ => 0
        };

    private static bool IsNeededObject(WebParameter parameter) => parameter.IsRequired &&
        parameter.Type is not NullableType && parameter.Type.GetKind() is WebTypeKind.Dictionary or WebTypeKind.Object;

    private string SignatureOf(WebMethod call) =>
        $"{Print(call.ReturnType)} {call.Name}({string.Join(", ", call.WebParameters.Select(PrintParameter))})";

    private string PrintParameter(WebParameter parameter)
    {
        var name = parameter.Name;
        var type = parameter.Type;
        var kind = type.GetKind();
        if (kind == WebTypeKind.List) return $"params ReadOnlySpan<{Print(type.GetElement())}> {name}";
        if (kind == WebTypeKind.Words) return $"{Print(type)} {name} = default";
        if (((IWebMember)parameter).MayBeAbsent && type.IsValue()) return $"{TypeOf(parameter)} {name} = null";
        return $"{Print(type)} {name}{(parameter.IsRequired ? "" : $" = {DefaultOf(parameter) ?? "null"}")}";
    }

    private void GenerateCall(WebMethod call)
    {
        NewLine();
        if (call.ReturnType.GetKind() == WebTypeKind.Nothing && call.Parameters.Count > 0 &&
            call.WebParameters.All(parameter => WordsOf(parameter) > 0))
        {
            // The calls made for each draw: all of one is written at once.
            GenerateWholeCall(call);
            return;
        }

        WriteLine("public " + SignatureOf(call));
        WriteOpenBraceAndIndent();
        if (call.IsCommand)
        {
            GenerateCommand(call);
        }
        else
        {
            WriteLine($"return ({Print(call.ReturnType)})Commands.CallEnum(this, \"{call.OriginalName}\", " +
                      $"\"{call.ReturnType.Declaration.OriginalName}\");");
        }

        UnindentAndWriteCloseBrace();
    }

    private void GenerateWholeCall(WebMethod call)
    {
        WriteLine("public unsafe " + SignatureOf(call));
        WriteOpenBraceAndIndent();
        var parameters = call.WebParameters.ToList();
        foreach (var parameter in parameters.Where(IsNeededObject)) GenerateNullCheck(parameter);

        // An object that is disposed throws here, before the command is begun.
        foreach (var parameter in parameters.Where(item => item.Type.GetKind() == WebTypeKind.Object))
        {
            var name = parameter.Name;
            WriteLine($"var {name}Id = {name}{(IsNeededObject(parameter) ? ".Id" : "?.Id ?? 0")};");
        }

        WriteLine($"var words = Commands.WriteWhole(GpuCommand.{call.CommandName}, this, {parameters.Sum(WordsOf)});");
        var at = 0;
        foreach (var parameter in parameters)
        {
            var name = parameter.Name;
            WriteLine(parameter.Type.GetKind() switch
            {
                WebTypeKind.Object => $"words[{at}] = {name}Id;",
                WebTypeKind.Boolean => $"words[{at}] = {name} ? 1 : 0;",
                WebTypeKind.Single => $"*(float*)(words + {at}) = {name};",
                WebTypeKind.UInt64 => $"*(ulong*)(words + {at}) = {name};",
                WebTypeKind.Double => $"*(double*)(words + {at}) = {name};",
                _ => $"words[{at}] = (int){name};"
            });
            at += WordsOf(parameter);
        }

        UnindentAndWriteCloseBrace();
    }

    private void GenerateCommand(WebMethod call)
    {
        var returns = call.ReturnType.GetKind();
        foreach (var parameter in call.WebParameters.Where(IsNeededObject)) GenerateNullCheck(parameter);

        var bytes = call.WebParameters.FirstOrDefault(parameter => parameter.Type.GetKind() == WebTypeKind.Bytes);
        if (bytes != null)
        {
            WriteLine("unsafe");
            WriteOpenBraceAndIndent();
            WriteLine($"fixed (byte* pinned = {bytes.Name})");
            WriteOpenBraceAndIndent();
        }

        // A call the page answers later goes alone: the ones before it are made first, and fail by themselves.
        if (returns == WebTypeKind.Promise) WriteLine("Commands.Flush();");
        WriteLine($"Commands.Begin(GpuCommand.{call.CommandName}, this);");
        if (returns == WebTypeKind.Object)
        {
            WriteLine($"var created = new {Print(call.ReturnType)}(Commands)" +
                      $"{(GivesBorrowed.Contains(call.CommandName) ? " { IsBorrowed = true }" : "")};");
            WriteLine("Commands.Write(created);");
        }

        foreach (var parameter in call.WebParameters)
        {
            if (parameter == bytes)
            {
                WriteLine($"Commands.Write(pinned, {bytes.Name}.Length);");
            }
            else
            {
                WriteMember(Commands, parameter, true);
            }
        }

        WriteLine(returns == WebTypeKind.Promise ? $"return {AnswerOf(call.ReturnType)};"
            : bytes == null ? "Commands.End();"
            : $"Commands.End({bytes.Name}.Length);");
        if (bytes != null)
        {
            UnindentAndWriteCloseBrace();
            UnindentAndWriteCloseBrace();
        }

        if (SpentByCall.Contains(call.CommandName)) WriteLine("Dispose();");
        if (call.CommandName == "QueueSubmit")
        {
            WriteLine("foreach (var commandBuffer in commandBuffers) commandBuffer.Dispose();");
            WriteLine("Commands.Flush();");
        }

        if (returns == WebTypeKind.Object) WriteLine("return created;");
    }

    private void GenerateNullCheck(WebParameter parameter) =>
        WriteLine($"ArgumentNullException.ThrowIfNull({parameter.Name});");
}
