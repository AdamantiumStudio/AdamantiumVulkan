using Adamantium.WebGpu.Generator.CodeGeneration;
using QuantumBinding.Generator.AST;
using QuantumBinding.Generator.CodeGeneration;
using QuantumBinding.Generator.Processors;

namespace Adamantium.WebGpu.Generator.Processors;

/// <summary>Generates the types whose members call the page: QuantumBinding's own pass generates the enums.</summary>
public sealed class WebGpuCodeGeneratorPass : CodeGeneratorPass
{
    public WebGpuCodeGeneratorPass()
    {
        CodeGeneratorPassKind = ExecutionPassKind.PerTranslationUnit;
        GeneratorSpecializations = GeneratorSpecializations.Classes | GeneratorSpecializations.Structs |
                                   GeneratorSpecializations.Unions;
    }

    protected override CodeGenerator OnCreateGenerator(GeneratorCategory category, params TranslationUnit[] units) =>
        new WebGpuCodeGenerator(ProcessingContext, units, category);

    protected override List<CodeGenerator> ProcessPerTypeCodeGeneration(TranslationUnit unit,
        GeneratorSpecializations specializations) => specializations switch
    {
        GeneratorSpecializations.Classes => ProcessDeclarations(unit.Classes, unit),
        GeneratorSpecializations.Structs => ProcessDeclarations(unit.Structs, unit),
        GeneratorSpecializations.Unions => ProcessDeclarations(unit.Unions, unit),
        _ => []
    };
}
