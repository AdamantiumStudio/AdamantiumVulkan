using Adamantium.WebGpu.Generator.Parser;
using QuantumBinding.Generator;

namespace Adamantium.WebGpu.Generator.Extensions;

public static class WebIdlModuleExtensions
{
    /// <summary>Has the module's file read as WebIDL.</summary>
    public static Module WithWebIdlParser(this Module module, WebIdlParserSettings settings)
    {
        module.MetadataProvider = new WebIdlParser(settings);
        return module;
    }
}
