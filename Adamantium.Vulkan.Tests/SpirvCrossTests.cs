using System.Runtime.InteropServices;
using Adamantium.Vulkan.Slang;
using Adamantium.Vulkan.Spirv.Cross;
using NUnit.Framework;

namespace Adamantium.Vulkan.Tests;

/// <summary>SPIRV-Cross writes a shader in another language out of its SPIR-V.</summary>
[TestFixture]
public class SpirvCrossTests
{
    [Test]
    public void AShader_IsWrittenInMetalsLanguage()
    {
        var spirv = Shaders.Compile(Shaders.Triangle, "VertexMain", SlangcStage.Vertex);
        Assert.That(SpirvContext.Create(out var context), Is.EqualTo(Result.Success));
        try
        {
            Assert.That(context.ParseSpirv(spirv, (ulong)spirv.Length / 4, out var parsed), Is.EqualTo(Result.Success));
            Assert.That(context.CreateCompiler(Backend.Msl, parsed, CaptureMode.TakeOwnership, out var compiler),
                Is.EqualTo(Result.Success));

            var result = compiler.Compile(out var source);

            Assert.That(result, Is.EqualTo(Result.Success), context.GetLastErrorString());
            Assert.That(Marshal.PtrToStringAnsi((nint)source), Does.Contain("#include <metal_stdlib>").And.Contain("vertex "));
        }
        finally
        {
            context.Destroy();
        }
    }
}
