using Adamantium.WebGpu.Generator.Idl;

namespace Adamantium.WebGpu.Generator.Generation;

/// <summary>The files of the binding, both halves, from the descriptions beside the generator.</summary>
public static class Binding
{
    public const string ScriptName = "webgpu.js";

    /// <summary>Every generated file by name, from the .idl files and page.js in <paramref name="folder"/>.</summary>
    public static IReadOnlyDictionary<string, string> Generate(string folder)
    {
        var document = new IdlDocument();
        IdlParser.Read(File.ReadAllText(Path.Combine(folder, "page.idl")), document);
        IdlParser.Read(File.ReadAllText(Path.Combine(folder, "webgpu.idl")), document);
        var api = new WebApi(document);
        var files = new CSharpWriter(api).Write().ToDictionary(file => file.Key + ".cs", file => file.Value);
        files.Add(ScriptName, new ScriptWriter(api).Write(File.ReadAllText(Path.Combine(folder, "page.js"))));
        return files;
    }
}
