using System.Linq;
using System.Runtime.InteropServices;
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

    // Slang takes [vk::invariant] since 2026.24.2: a platform's binaries left at an earlier one fail here.
    [Test]
    public void SlangMarksAPositionInvariant_WhereTheShaderAsks([Values(false, true)] bool asked)
    {
        var source = $$"""
            struct Placed { {{(asked ? "[vk::invariant] " : "")}}float4 position : SV_Position; };

            [shader("vertex")]
            Placed VertexMain(float4 position : POSITION)
            {
                Placed placed;
                placed.position = position;
                return placed;
            }
            """;
        const uint decorate = 4u << 16 | 71, builtIn = 11, position = 0, decorateFlag = 3u << 16 | 71, invariant = 18;

        var words = MemoryMarshal.Cast<byte, uint>(Shaders.Compile(source, "VertexMain", SlangcStage.Vertex)).ToArray();

        var placed = Enumerable.Range(0, words.Length - 3).Single(at =>
            words[at] == decorate && words[at + 2] == builtIn && words[at + 3] == position);
        var marks = Enumerable.Range(0, words.Length - 2).Count(at =>
            words[at] == decorateFlag && words[at + 1] == words[placed + 1] && words[at + 2] == invariant);
        Assert.That(marks, Is.EqualTo(asked ? 1 : 0));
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

    [Test]
    public void SpirvCross_ReadsTheSceneARayIsTracedThrough()
    {
        const string source = """
            [[vk::binding(1, 0)]] RaytracingAccelerationStructure scene;
            [[vk::binding(2, 0)]] RWStructuredBuffer<uint> met;

            [shader("compute")]
            [numthreads(1, 1, 1)]
            void ComputeMain()
            {
                RayDesc ray;
                ray.Origin = 0;
                ray.Direction = float3(0, 0, 1);
                ray.TMin = 0;
                ray.TMax = 100;
                RayQuery<RAY_FLAG_NONE> query;
                query.TraceRayInline(scene, RAY_FLAG_NONE, 0xFF, ray);
                query.Proceed();
                met[0] = query.CommittedStatus();
            }
            """;
        using var reflection = new SpirvReflection(Shaders.Compile(source, "ComputeMain", SlangcStage.Compute));

        var result = reflection.Disassemble();
        var scene = result.AccelerationStructures.Single().Description;

        Assert.Multiple(() =>
        {
            Assert.That(scene.Name, Is.EqualTo("scene"));
            Assert.That(scene.SlotIndex, Is.EqualTo(1u));
            Assert.That(result.AllResources, Has.Count.EqualTo(2), "the ray itself is bound nowhere");
        });
    }

    // SPIRV-Cross has no list of ray queries, and leaves the count as it was when it refuses.
    [Test]
    public void SpirvCross_RefusingAList_GivesNone_WhateverTheCountWasBefore()
    {
        var spirv = Shaders.Compile(Shaders.Lit, "FragmentMain", SlangcStage.Fragment);
        SpirvContext.Create(out var context);
        try
        {
            context.ParseSpirv(spirv, (ulong)spirv.Length / 4, out var parsed);
            context.CreateCompiler(Backend.Hlsl, parsed, CaptureMode.TakeOwnership, out var compiler);
            compiler.CreateShaderResources(out var resources);
            resources.GetResourceListForType(ResourceType.UniformBuffer, out var buffers, out var count);
            Assert.That(count, Is.EqualTo(1UL));
            Assert.That(buffers, Has.Length.EqualTo(1));

            var result = resources.GetResourceListForType(ResourceType.RayQuery, out var queries, out count);

            Assert.That(result, Is.EqualTo(Spirv.Cross.Result.ErrorInvalidArgument));
            Assert.That(count, Is.Zero);
            Assert.That(queries, Is.Empty);
        }
        finally
        {
            context.Destroy();
        }
    }
}
