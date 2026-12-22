using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using NUnit.Framework;
using QuantumBinding.Utils;

namespace Adamantium.Metal.Tests;

/// <summary>What the bindings do around a call: text, arrays, errors, callbacks and who releases what.</summary>
[TestFixture, Platform("MacOsX")]
public unsafe class BindingTests
{
    private const string Shaders = """
        #include <metal_stdlib>
        using namespace metal;
        kernel void first(device uint *values [[buffer(0)]], uint index [[thread_position_in_grid]]) { values[index] = index; }
        kernel void second(device uint *values [[buffer(0)]], uint index [[thread_position_in_grid]]) { values[index] = 1; }
        """;

    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    [Test]
    public void Text_ComesBackAsItWasGiven()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var buffer = device.NewBuffer(16, ResourceOptions.StorageModeShared);
        buffer.Label = "Буфер 🔺";

        Assert.That(buffer.Label, Is.EqualTo("Буфер 🔺"));
        Assert.That(device.Name, Is.Not.Empty);
    }

    [Test]
    public void ABuffer_HoldsTheBytesItWasMadeFrom()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        uint[] values = [1, 2, 3, 4];
        fixed (uint* source = values)
        {
            using var buffer = device.NewBuffer((nuint)source, 16, ResourceOptions.StorageModeShared);

            Assert.That(new ReadOnlySpan<uint>((void*)buffer.Contents(), 4).ToArray(), Is.EqualTo(values));
            Assert.That(buffer.Length, Is.EqualTo(16));
        }
    }

    [Test]
    public void ALibrary_NamesItsFunctions()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var library = device.NewLibrary(Shaders, null);

        Assert.That(library.FunctionNames, Is.EquivalentTo(new[] { "first", "second" }));
    }

    [Test]
    public void AShaderWithAMistake_ThrowsWhatTheCompilerSays()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        var error = Assert.Throws<NSErrorException>(() => device.NewLibrary("kernel void broken( {", null));

        Assert.Multiple(() =>
        {
            Assert.That(error.Domain, Is.EqualTo("MTLLibraryErrorDomain"));
            Assert.That((LibraryError)error.Code, Is.EqualTo(LibraryError.CompileFailure));
            Assert.That(error.Message, Does.Contain("error"));
        });
    }

    [Test]
    public void ACallback_IsCalledWithItsObjects()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var done = new ManualResetEventSlim();
        string[] names = [];
        var failure = string.Empty;
        device.NewLibrary(Shaders, null, (library, error) =>
        {
            names = library.FunctionNames;
            failure = error == null ? "none" : error.Description;
            done.Set();
        });

        Assert.That(done.Wait(Patience), Is.True);
        Assert.That(names, Is.EquivalentTo(new[] { "first", "second" }));
        Assert.That(failure, Is.EqualTo("none"));
    }

    [Test]
    public void Disposing_ReleasesTheObject()
    {
        using var device = ThisMachinesMetal.Open();
        using var released = new ManualResetEventSlim();
        var size = (nuint)Environment.SystemPageSize;
        var memory = (nuint)NativeMemory.AlignedAlloc(size, size);
        nuint releasedMemory = 0;

        // The pool lets go of what the calls autoreleased; what is owned stays until it is disposed.
        Buffer buffer;
        using (AutoreleasePool.Create())
        {
            buffer = device.NewBuffer(memory, size, ResourceOptions.StorageModeShared, (pointer, _) =>
            {
                releasedMemory = pointer;
                released.Set();
            });
        }

        Assert.That(released.IsSet, Is.False);
        using (AutoreleasePool.Create())
        {
            buffer.Dispose();
        }

        Assert.That(released.Wait(Patience), Is.True);
        Assert.That(releasedMemory, Is.EqualTo(memory));
        NativeMemory.AlignedFree((void*)memory);
    }

    [Test]
    public void ACallback_IsLetGoWithItsBlock()
    {
        using var device = ThisMachinesMetal.Open();
        var callback = MakeBufferWithCallback(device);
        for (var i = 0; i < 100 && callback.IsAlive; i++)
        {
            Thread.Sleep(20);
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.That(callback.IsAlive, Is.False);
    }

    [Test]
    public void ObjectsOfAnOwnedArray_LiveUntilDisposed()
    {
        using var device = ThisMachinesMetal.Open();
        var count = GetRetainCount(device.NativePointer);
        using (AutoreleasePool.Create())
        {
            var devices = MetalNative.CopyAllDevices();
            Assert.That(devices.Select(copy => copy.NativePointer), Does.Contain(device.NativePointer));
            foreach (var copy in devices)
            {
                copy.Dispose();
            }
        }

        Assert.That(GetRetainCount(device.NativePointer), Is.EqualTo(count), "each was released as often as it was kept");
    }

    [Test]
    public void Retain_KeepsAnObjectOfAnother()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var buffer = device.NewBuffer(16, ResourceOptions.StorageModeShared);
        using var descriptor = new ResidencySetDescriptor();
        using var residency = device.NewResidencySet(descriptor);
        residency.AddAllocation(buffer);
        residency.Commit();
        var count = GetRetainCount(buffer.NativePointer);
        var borrowed = residency.AllAllocations[0];
        borrowed.Retain();
        Assert.That(GetRetainCount(buffer.NativePointer), Is.GreaterThan(count), "Retain keeps a borrowed one");
        borrowed.Dispose();
    }

    [Test]
    public void ADisposedObject_ThrowsInsteadOfAnsweringNothing()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var descriptor = new RenderPassDescriptor();
        var texture = device.NewTexture(TextureDescriptor.Texture2DDescriptor(PixelFormat.RGBA8Unorm, 4, 4, false));
        texture.Dispose();
        texture.Dispose();

        Assert.Throws<ObjectDisposedException>(() => _ = texture.Width);
        Assert.Throws<ObjectDisposedException>(() => descriptor.ColorAttachments[0].Texture = texture);
    }

    [Test]
    public void AnObjectTheLibraryRefuses_Throws()
    {
        using var device = ThisMachinesMetal.Open();

        Assert.Throws<ArgumentException>(() => _ = new TensorExtents());
        Assert.Throws<ArgumentException>(() => _ = new NSURL(string.Empty));
        Assert.Throws<ArgumentNullException>(() => _ = new NSURL(null));
    }

    [Test]
    public void AStitchedNode_IsANode()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var input = new FunctionStitchingInputNode(1);
        using var node = new FunctionStitchingFunctionNode("add", [input, input], []);

        Assert.That(node.Arguments.Select(argument => argument.NativePointer),
            Is.EqualTo(new[] { input.NativePointer, input.NativePointer }));
        Assert.Throws<ArgumentException>(() => _ = new FunctionStitchingFunctionNode("add", [null], []));
    }

    [Test]
    public void AnIndexer_KeepsWhatIsSet()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var descriptor = new RenderPassDescriptor();
        using var attachment = new RenderPassColorAttachmentDescriptor();
        attachment.ClearColor = new ClearColor { Red = 0.25, Green = 0.5, Blue = 0.75, Alpha = 1 };
        attachment.LoadAction = LoadAction.Clear;
        descriptor.ColorAttachments[1] = attachment;

        var kept = descriptor.ColorAttachments[1];
        Assert.That(kept.ClearColor, Is.EqualTo(attachment.ClearColor));
        Assert.That(kept.LoadAction, Is.EqualTo(LoadAction.Clear));
    }

    [Test]
    public void AnArrayOfObjects_GoesInAndComesBack()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var descriptor = new ResidencySetDescriptor();
        using var set = device.NewResidencySet(descriptor);
        using var first = device.NewBuffer(16, ResourceOptions.StorageModeShared);
        using var second = device.NewBuffer(32, ResourceOptions.StorageModeShared);
        set.AddAllocations([first, second], 2);
        set.Commit();

        Assert.That(set.AllAllocations.Select(allocation => allocation.NativePointer),
            Is.EquivalentTo(new[] { first.NativePointer, second.NativePointer }));
    }

    [Test]
    public void AnOutputObject_IsGivenBack()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var library = device.NewLibrary(Shaders, null);
        using var function = library.NewFunction("first");
        using var pipeline = device.NewComputePipelineState(function, PipelineOption.BindingInfo, out var reflection);

        Assert.That(pipeline.MaxTotalThreadsPerThreadgroup, Is.GreaterThan(0));
        Assert.That(reflection.Bindings.Select(binding => binding.Name), Is.EqualTo(new[] { "values" }));
    }

    [Test]
    public void ALibraryThatIsNotOne_ThrowsWhatMetalSays()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.Open();
        using var url = new NSURL("/there is no/such.metallib");
        using var data = new DispatchData([1, 2, 3, 4]);

        Assert.That(url.Path, Is.EqualTo("/there is no/such.metallib"));
        Assert.That(Assert.Throws<NSErrorException>(() => device.NewLibrary(url)).Message, Is.Not.Empty);
        Assert.That(Assert.Throws<NSErrorException>(() => device.NewLibrary(data)).Message, Is.Not.Empty);
    }

    // A method of its own, so that none of its locals keeps the callback.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference MakeBufferWithCallback(Device device)
    {
        var size = (nuint)Environment.SystemPageSize;
        var memory = (nuint)NativeMemory.AlignedAlloc(size, size);
        // It captures the memory: one that captures nothing is kept by the compiler.
        Action<nuint, ulong> callback = (_, _) => NativeMemory.AlignedFree((void*)memory);
        using var pool = AutoreleasePool.Create();
        using var buffer = device.NewBuffer(memory, size, ResourceOptions.StorageModeShared, callback);
        return new WeakReference(callback);
    }

    [DllImport("/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation", EntryPoint = "CFGetRetainCount", ExactSpelling = true)]
    private static extern nint GetRetainCount(nuint instance);
}
