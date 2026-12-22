using System;
using System.Linq;
using System.Threading;
using NUnit.Framework;
using QuantumBinding.Utils;

namespace Adamantium.Metal.Tests;

/// <summary>A triangle drawn off screen by Metal 4 and read back: the compiler, a pipeline, an argument table, a residency
/// set, a render pass and the queue all get what was meant, or the pixels say otherwise.</summary>
[TestFixture, Platform("MacOsX")]
public unsafe class DrawingTests
{
    private const int Size = 64;

    private const string Shaders = """
        #include <metal_stdlib>
        using namespace metal;
        vertex float4 vertexMain(uint index [[vertex_id]], constant packed_float2 *corners [[buffer(0)]])
        {
            return float4(corners[index], 0, 1);
        }
        fragment float4 fragmentMain(constant float4 &tint [[buffer(1)]])
        {
            return tint;
        }
        """;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    // Wide at the bottom of the picture (Metal's y points up), a point at the top; then its color.
    private static readonly float[] Corners = [-0.5f, -0.5f, 0.5f, -0.5f, 0.0f, 0.5f];
    private static readonly float[] Tint = [1, 0, 0, 1];

    [Test]
    public void ATriangle_IsDrawnWhereItsCornersAre_InTheColorGiven()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        var pixels = DrawTriangle(device);
        var red = Enumerable.Range(0, Size * Size).Count(index => ColorAt(pixels, index % Size, index / Size) == "255 0 0 255");

        Assert.Multiple(() =>
        {
            Assert.That(ColorAt(pixels, 32, 32), Is.EqualTo("255 0 0 255"), "the middle, inside");
            Assert.That(ColorAt(pixels, 0, 0), Is.EqualTo("0 0 255 255"), "a corner, cleared");
            Assert.That(ColorAt(pixels, Size - 1, Size - 1), Is.EqualTo("0 0 255 255"), "the other corner, cleared");
            Assert.That(ColorAt(pixels, 20, 45), Is.EqualTo("255 0 0 255"), "near the wide edge, inside");
            Assert.That(ColorAt(pixels, 20, 18), Is.EqualTo("0 0 255 255"), "as far out near the point, outside");
            // Half of a 32 by 32 square.
            Assert.That(red, Is.InRange(480, 544), "as many pixels as the triangle covers");
        });
    }

    private static byte[] DrawTriangle(Device device)
    {
        using var pipeline = CreatePipeline(device);
        using var target = CreateTarget(device);
        using var corners = CreateBuffer(device, Corners);
        using var tint = CreateBuffer(device, Tint);

        using var residencyDescriptor = new ResidencySetDescriptor();
        using var residency = device.NewResidencySet(residencyDescriptor);
        residency.AddAllocations([target, corners, tint], 3);
        residency.Commit();

        using var tableDescriptor = new ArgumentTableDescriptor { MaxBufferBindCount = 2 };
        using var table = device.NewArgumentTable(tableDescriptor);
        table.SetAddress(corners.GpuAddress, 0);
        table.SetAddress(tint.GpuAddress, 1);

        using var pass = new RenderPassDescriptor();
        var color = pass.ColorAttachments[0];
        color.Texture = target;
        color.LoadAction = LoadAction.Clear;
        color.StoreAction = StoreAction.Store;
        color.ClearColor = new ClearColor { Blue = 1, Alpha = 1 };

        using var queue = device.NewCommandQueue();
        using var allocator = device.NewCommandAllocator();
        using var commands = device.NewCommandBuffer();
        commands.BeginCommandBuffer(allocator);
        commands.UseResidencySet(residency);
        var encoder = commands.RenderCommandEncoder(pass);
        encoder.SetRenderPipelineState(pipeline);
        encoder.SetViewport(new Viewport { Width = Size, Height = Size, Zfar = 1 });
        encoder.SetArgumentTable(table, RenderStages.Vertex | RenderStages.Fragment);
        encoder.DrawPrimitives(PrimitiveType.Triangle, 0, 3);
        encoder.EndEncoding();
        commands.EndCommandBuffer();
        CommitAndWait(queue, commands);

        var pixels = new byte[Size * Size * 4];
        fixed (byte* destination = pixels)
        {
            var region = new Region { Size = new Size { Width = Size, Height = Size, Depth = 1 } };
            target.GetBytes((nuint)destination, Size * 4, region, 0);
        }

        return pixels;
    }

    private static RenderPipelineState CreatePipeline(Device device)
    {
        using var compilerDescriptor = new CompilerDescriptor();
        using var compiler = device.NewCompiler(compilerDescriptor);
        using var libraryDescriptor = new LibraryDescriptor { Source = Shaders };
        using var library = compiler.NewLibrary(libraryDescriptor);
        using var vertex = new LibraryFunctionDescriptor { Name = "vertexMain", Library = library };
        using var fragment = new LibraryFunctionDescriptor { Name = "fragmentMain", Library = library };
        using var descriptor = new RenderPipelineDescriptor
        {
            VertexFunctionDescriptor = vertex,
            FragmentFunctionDescriptor = fragment
        };
        descriptor.ColorAttachments[0].PixelFormat = PixelFormat.RGBA8Unorm;

        return compiler.NewRenderPipelineState(descriptor, null);
    }

    private static Texture CreateTarget(Device device)
    {
        var descriptor = TextureDescriptor.Texture2DDescriptor(PixelFormat.RGBA8Unorm, Size, Size, false);
        descriptor.Usage = TextureUsage.RenderTarget;
        descriptor.StorageMode = StorageMode.Shared;
        return device.NewTexture(descriptor);
    }

    private static Buffer CreateBuffer(Device device, float[] values)
    {
        fixed (float* source = values)
        {
            return device.NewBuffer((nuint)source, (ulong)values.Length * sizeof(float), ResourceOptions.StorageModeShared);
        }
    }

    private static void CommitAndWait(CommandQueue queue, CommandBuffer commands)
    {
        using var done = new ManualResetEventSlim();
        var failure = string.Empty;
        using var options = new CommitOptions();
        options.AddFeedbackHandler(feedback =>
        {
            failure = feedback.Error == null ? string.Empty : feedback.Error.Description;
            done.Set();
        });
        queue.Commit([commands], 1, options);

        Assert.That(done.Wait(Patience), Is.True, "the device is done in time");
        Assert.That(failure, Is.Empty, "what the device says of the commands");
    }

    private static string ColorAt(byte[] pixels, int x, int y)
    {
        return string.Join(' ', pixels.AsSpan((y * Size + x) * 4, 4).ToArray());
    }
}
