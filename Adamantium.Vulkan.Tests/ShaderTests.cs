using System.Linq;
using Adamantium.Vulkan.Core;
using Adamantium.Vulkan.Slang;
using Adamantium.Vulkan.Spirv.Cross;
using Adamantium.Vulkan.Spirv.Reflection;
using NUnit.Framework;

namespace Adamantium.Vulkan.Tests;

/// <summary>Slang compiles to SPIR-V the device takes, and SPIRV-Cross reads back what the SPIR-V binds.</summary>
[TestFixture]
public class ShaderTests
{
    [Test]
    public void SlangCompiles_SpirvTheDeviceTakes()
    {
        var vertex = Shaders.Compile(Shaders.Triangle, "VertexMain", SlangcStage.Vertex);
        var fragment = Shaders.Compile(Shaders.Triangle, "FragmentMain", SlangcStage.Fragment);

        Assert.Multiple(() =>
        {
            Assert.That(Shaders.FirstWord(vertex), Is.EqualTo(Shaders.SpirvMagic));
            Assert.That(Shaders.FirstWord(fragment), Is.EqualTo(Shaders.SpirvMagic));
            Assert.That(vertex.Length % 4, Is.Zero, "SPIR-V is words");
        });

        var vulkan = ThisMachinesVulkan.Open();
        string[] errors;
        try
        {
            foreach (var spirv in new[] { vertex, fragment })
            {
                var module = vulkan.Device.CreateShaderModule(new ShaderModuleCreateInfo { PCodeBytes = spirv });
                Assert.That(module, Is.Not.Null);
                vulkan.Device.DestroyShaderModule(module);
            }
        }
        finally
        {
            errors = vulkan.Close();
        }

        Assert.That(errors, Is.Empty, "the validation layer's errors");
    }

    [Test]
    public void SpirvCross_ReadsWhatTheShaderBinds_WhereAndHowLarge()
    {
        var spirv = Shaders.Compile(Shaders.Lit, "FragmentMain", SlangcStage.Fragment);
        using var reflection = new SpirvReflection(spirv);

        var result = reflection.Disassemble();
        foreach (var resource in result.AllResources)
            TestContext.Out.WriteLine(resource);

        var light = result.UniformBuffers.Single().Description;
        var albedo = result.Images.Single().Description;
        var sampler = result.Samplers.Single().Description;
        var members = Enumerable.Range(0, (int)result.UniformBuffers.Single().VariablesCount)
            .Select(index => result.UniformBuffers.Single().GetVariable((uint)index)).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(light.DescriptorSet, Is.Zero);
            Assert.That(light.SlotIndex, Is.Zero);
            Assert.That(light.Size, Is.EqualTo(32UL), "float4, float3 and a float packed after it");
            Assert.That(members.Select(member => member.Offset), Is.EqualTo(new uint[] { 0, 16, 28 }));
            Assert.That(albedo.SlotIndex, Is.EqualTo(1u));
            Assert.That(sampler.SlotIndex, Is.EqualTo(2u));
        });
    }

    [Test]
    public void SpirvCross_ReadsWhatAnImageIs_AndHowManyColorsAreWritten()
    {
        const string source = """
            struct Colors { float4 first : SV_Target0; float4 second : SV_Target1; float depth : SV_Depth; };

            [[vk::binding(0, 0)]] Texture2D plain;
            [[vk::binding(1, 0)]] Texture2DArray<uint> layers;
            [[vk::binding(2, 0)]] Texture2DMS<float4> samples;

            [shader("fragment")]
            Colors FragmentMain(float4 at : SV_Position)
            {
                int2 texel = int2(at.xy);
                Colors colors;
                colors.first = plain.Load(int3(texel, 0));
                colors.second = samples.Load(texel, 0) * layers.Load(int4(texel, 1, 0));
                colors.depth = 0.5;
                return colors;
            }
            """;
        using var reflection = new SpirvReflection(Shaders.Compile(source, "FragmentMain", SlangcStage.Fragment));

        var result = reflection.Disassemble();
        var images = result.Images.Select(image => image.Description).OrderBy(image => image.SlotIndex).ToArray();

        Assert.Multiple(() =>
        {
            Assert.That(images.Select(image => image.IsArrayedImage), Is.EqualTo(new[] { false, true, false }));
            Assert.That(images.Select(image => image.IsMultisampledImage), Is.EqualTo(new[] { false, false, true }));
            Assert.That(images.Select(image => image.SampledType),
                Is.EqualTo(new[] { Basetype.Fp32, Basetype.Uint32, Basetype.Fp32 }));
            Assert.That(images.Select(image => image.IsDepthImage), Is.All.False);
            Assert.That(result.OutputCount, Is.EqualTo(2u), "the depth is no color");
        });
    }
}
