using System;
using System.Linq;
using System.Runtime.Intrinsics;
using NUnit.Framework;
using QuantumBinding.Utils;

namespace Adamantium.Metal.Tests;

/// <summary>MetalFX at work: a gray wall seen through noise, denoised and scaled up by the temporal denoised
/// scaler.</summary>
[TestFixture, Platform("MacOsX")]
public unsafe class DenoisingTests
{
    private const int InputSize = 128;
    private const int OutputSize = 256;
    private const int Frames = 16;
    private const float Gray = 0.5f;

    // Four halves a pixel.
    private const int PixelBytes = 8;

    [Test]
    public void ANoisyWall_ComesOutGrayAndEven()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        if (!TemporalDenoisedScalerDescriptor.SupportsMetal4FX(device))
        {
            Assert.Ignore("MetalFX has no denoiser for this device");
        }

        var values = Denoise(device);
        var mean = values.Average();
        var spread = Math.Sqrt(values.Average(value => (value - mean) * (value - mean)));

        Assert.Multiple(() =>
        {
            Assert.That(mean, Is.EqualTo(Gray).Within(0.05), "as bright as the wall");
            // Every pixel given is black or white, half away from the gray.
            Assert.That(spread, Is.LessThan(0.1), "how far its pixels are from one another");
        });
    }

    [Test]
    public void AMatrix_IsTheSameWhenReadBack()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        if (!TemporalDenoisedScalerDescriptor.SupportsMetal4FX(device))
        {
            Assert.Ignore("MetalFX has no denoiser for this device");
        }

        using var scaler = CreateScaler(device);
        var given = new SimdFloat4x4();
        for (var column = 0; column < 4; column++)
        {
            given.Columns[column] = Vector128.Create(column, column + 0.25f, column + 0.5f, column + 0.75f);
        }

        scaler.WorldToViewMatrix = given;
        var read = scaler.WorldToViewMatrix;

        for (var column = 0; column < 4; column++)
        {
            Assert.That(read.Columns[column], Is.EqualTo(given.Columns[column]), $"column {column}");
        }
    }

    private static float[] Denoise(Device device)
    {
        using var scaler = CreateScaler(device);
        using var color = CreateInput(device, PixelFormat.RGBA16Float);
        using var depth = CreateInput(device, PixelFormat.R32Float);
        using var motion = CreateInput(device, PixelFormat.RG16Float);
        using var diffuse = CreateInput(device, PixelFormat.RGBA8Unorm);
        using var specular = CreateInput(device, PixelFormat.RGBA8Unorm);
        using var normal = CreateInput(device, PixelFormat.RGBA16Float);
        using var roughness = CreateInput(device, PixelFormat.R8Unorm);
        using var output = CreateOutput(device);
        using var result = device.NewBuffer(OutputSize * OutputSize * PixelBytes, ResourceOptions.StorageModeShared);
        using var fence = device.NewFence();

        Fill(depth, 1, _ => 0.5f);
        Fill(motion, 2, _ => Half.Zero);
        Fill(diffuse, 4, _ => (byte)128);
        Fill(specular, 4, _ => (byte)10);
        Fill(normal, 4, index => index % 4 == 2 ? Half.One : Half.Zero);
        Fill(roughness, 1, _ => byte.MaxValue);

        scaler.ColorTexture = color;
        scaler.DepthTexture = depth;
        scaler.MotionTexture = motion;
        scaler.DiffuseAlbedoTexture = diffuse;
        scaler.SpecularAlbedoTexture = specular;
        scaler.NormalTexture = normal;
        scaler.RoughnessTexture = roughness;
        scaler.OutputTexture = output;
        scaler.MotionVectorScaleX = InputSize;
        scaler.MotionVectorScaleY = InputSize;
        scaler.Fence = fence;

        using var residencyDescriptor = new ResidencySetDescriptor();
        using var residency = device.NewResidencySet(residencyDescriptor);
        residency.AddAllocations([color, depth, motion, diffuse, specular, normal, roughness, output, result], 9);
        residency.Commit();

        using var queue = device.NewCommandQueue();
        using var allocator = device.NewCommandAllocator();
        using var commands = device.NewCommandBuffer();
        var random = new Random(1);
        for (var frame = 0; frame < Frames; frame++)
        {
            var light = 0f;
            Fill(color, 4, index =>
            {
                light = index % 4 == 0 ? random.Next(2) : light;
                return index % 4 == 3 ? Half.One : (Half)light;
            });

            scaler.ShouldResetHistory = frame == 0;
            commands.BeginCommandBuffer(allocator);
            commands.UseResidencySet(residency);
            scaler.EncodeToCommandBuffer(commands);
            if (frame == Frames - 1)
            {
                Copy(commands, output, result, fence);
            }

            commands.EndCommandBuffer();
            DeviceWork.CommitAndWait(queue, commands);
        }

        var halves = new ReadOnlySpan<Half>((void*)result.Contents(), OutputSize * OutputSize * 4);
        var values = new float[OutputSize * OutputSize];
        for (var pixel = 0; pixel < values.Length; pixel++)
        {
            values[pixel] = (float)halves[pixel * 4];
        }

        return values;
    }

    private static TemporalDenoisedScaler CreateScaler(Device device)
    {
        using var compilerDescriptor = new CompilerDescriptor();
        using var compiler = device.NewCompiler(compilerDescriptor);
        using var descriptor = new TemporalDenoisedScalerDescriptor
        {
            ColorTextureFormat = PixelFormat.RGBA16Float,
            DepthTextureFormat = PixelFormat.R32Float,
            MotionTextureFormat = PixelFormat.RG16Float,
            DiffuseAlbedoTextureFormat = PixelFormat.RGBA8Unorm,
            SpecularAlbedoTextureFormat = PixelFormat.RGBA8Unorm,
            NormalTextureFormat = PixelFormat.RGBA16Float,
            RoughnessTextureFormat = PixelFormat.R8Unorm,
            OutputTextureFormat = PixelFormat.RGBA16Float,
            InputWidth = InputSize,
            InputHeight = InputSize,
            OutputWidth = OutputSize,
            OutputHeight = OutputSize,
            RequiresSynchronousInitialization = true
        };

        var scaler = descriptor.NewTemporalDenoisedScaler(device, compiler);
        Assert.That(scaler, Is.Not.Null, "MetalFX says it has a denoiser and makes none");
        return scaler;
    }

    private static Texture CreateInput(Device device, PixelFormat format)
    {
        var descriptor = TextureDescriptor.Texture2DDescriptor(format, InputSize, InputSize, false);
        descriptor.Usage = TextureUsage.ShaderRead;
        descriptor.StorageMode = StorageMode.Shared;
        return device.NewTexture(descriptor);
    }

    private static Texture CreateOutput(Device device)
    {
        var descriptor = TextureDescriptor.Texture2DDescriptor(PixelFormat.RGBA16Float, OutputSize, OutputSize, false);
        descriptor.Usage = TextureUsage.ShaderRead | TextureUsage.ShaderWrite | TextureUsage.RenderTarget;
        descriptor.StorageMode = StorageMode.Private;
        return device.NewTexture(descriptor);
    }

    private static void Fill<T>(Texture texture, int channels, Func<int, T> valueAt) where T : unmanaged
    {
        var values = new T[InputSize * InputSize * channels];
        for (var index = 0; index < values.Length; index++)
        {
            values[index] = valueAt(index);
        }

        fixed (T* source = values)
        {
            var region = new Region { Size = new Size { Width = InputSize, Height = InputSize, Depth = 1 } };
            texture.ReplaceRegion(region, 0, (nuint)source, (ulong)(InputSize * channels * sizeof(T)));
        }
    }

    private static void Copy(CommandBuffer commands, Texture source, Buffer destination, Fence fence)
    {
        var encoder = commands.ComputeCommandEncoder();
        encoder.WaitForFence(fence, Stages.Blit);
        var size = new Size { Width = OutputSize, Height = OutputSize, Depth = 1 };
        encoder.CopyFromTexture(source, 0, 0, new Origin(), size, destination, 0, OutputSize * PixelBytes,
            OutputSize * OutputSize * PixelBytes);
        encoder.EndEncoding();
    }
}
