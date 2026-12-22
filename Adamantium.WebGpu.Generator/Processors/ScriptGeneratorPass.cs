using Adamantium.WebGpu.Generator.CodeGeneration;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.CodeGeneration;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Generates the page's half of the binding, one script after <paramref name="handWritten"/>.</summary>
public sealed class ScriptGeneratorPass : CodeGeneratorPass
{
    private readonly string _handWritten;

    public ScriptGeneratorPass(string handWritten)
    {
        _handWritten = handWritten;
        CodeGeneratorPassKind = ExecutionPassKind.PerTranslationUnit;
        GeneratorSpecializations = GeneratorSpecializations.None;
    }

    protected override CodeGenerator OnCreateGenerator(GeneratorCategory category, params TranslationUnit[] units) =>
        new WebGpuScriptGenerator(ProcessingContext, units, _handWritten);

    protected override List<CodeGenerator> ProcessPerTypeCodeGeneration(TranslationUnit unit,
        GeneratorSpecializations specializations) => [];
}
