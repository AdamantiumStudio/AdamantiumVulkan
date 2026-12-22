using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using NUnit.Framework;
using QuantumBinding.Utils;

namespace Adamantium.Metal.Tests;

// In here, so that it comes before Metal's own Type.
using Type = System.Type;

/// <summary>All the bindings against the objects of this system: the classes are there, the objects take the messages that
/// are sent to them, and a property gives back what it was set to.</summary>
[TestFixture, Platform("MacOsX")]
public class MessageTests
{
    private const string RuntimePath = "/usr/lib/libobjc.A.dylib";

    private const string Shaders = """
        #include <metal_stdlib>
        using namespace metal;
        kernel void fill(device uint *values [[buffer(0)]]) { values[0] = 1; }
        """;

    [Test]
    public void EveryClass_IsKnownToTheSystem()
    {
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        var classes = FindClasses();

        Assert.That(classes, Is.Not.Empty);
        Assert.Multiple(() =>
        {
            foreach (var type in classes)
            {
                Assert.DoesNotThrow(() => RuntimeHelpers.RunClassConstructor(type.TypeHandle), type.Name);
            }
        });
    }

    [Test]
    public void ACreatedObject_TakesEveryMessage()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        var missing = new List<string>();
        var types = FindCreatableClasses();
        foreach (var type in types)
        {
            using var instance = (NSObject)Activator.CreateInstance(type);
            missing.AddRange(FindMissingMessages(instance));
        }

        Assert.That(types, Has.Length.GreaterThan(90));
        Assert.That(missing, Is.Empty);
    }

    [Test]
    public void AnObjectOfTheDevice_TakesEveryMessage()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        using var buffer = device.NewBuffer(256, ResourceOptions.StorageModeShared);
        var textureDescriptor = TextureDescriptor.Texture2DDescriptor(PixelFormat.RGBA8Unorm, 16, 8, false);
        textureDescriptor.Usage = TextureUsage.RenderTarget;
        using var texture = device.NewTexture(textureDescriptor);
        using var queue = device.NewCommandQueue();
        using var allocator = device.NewCommandAllocator();
        using var commands = device.NewCommandBuffer();
        using var sharedEvent = device.NewSharedEvent();
        using var fence = device.NewFence();
        using var compilerDescriptor = new CompilerDescriptor();
        using var compiler = device.NewCompiler(compilerDescriptor);
        using var residencyDescriptor = new ResidencySetDescriptor();
        using var residency = device.NewResidencySet(residencyDescriptor);
        using var tableDescriptor = new ArgumentTableDescriptor { MaxBufferBindCount = 1 };
        using var table = device.NewArgumentTable(tableDescriptor);
        using var samplerDescriptor = new SamplerDescriptor();
        using var sampler = device.NewSamplerState(samplerDescriptor);
        using var depthDescriptor = new DepthStencilDescriptor();
        using var depth = device.NewDepthStencilState(depthDescriptor);
        using var heapDescriptor = new HeapDescriptor { Size = 1 << 20 };
        using var heap = device.NewHeap(heapDescriptor);
        using var library = device.NewLibrary(Shaders, null);
        using var function = library.NewFunction("fill");
        using var pipeline = device.NewComputePipelineState(function);

        commands.BeginCommandBuffer(allocator);
        var compute = commands.ComputeCommandEncoder();
        var missing = FindMissingMessages(compute).ToList();
        compute.EndEncoding();
        using var pass = new RenderPassDescriptor();
        pass.ColorAttachments[0].Texture = texture;
        var render = commands.RenderCommandEncoder(pass);
        missing.AddRange(FindMissingMessages(render));
        render.EndEncoding();
        commands.EndCommandBuffer();

        NSObject[] objects =
        [
            device, buffer, texture, queue, allocator, commands, sharedEvent, fence, compiler, residency, table, sampler, depth,
            heap, library, function, pipeline
        ];
        missing.AddRange(objects.SelectMany(FindMissingMessages));

        Assert.That(missing, Is.Empty);
    }

    [Test]
    public void EveryProperty_GivesBackWhatItWasSetTo()
    {
        using var pool = AutoreleasePool.Create();
        using var device = ThisMachinesMetal.OpenWithAllOfTheHeaders();
        var count = 0;
        Assert.Multiple(() =>
        {
            foreach (var type in FindCreatableClasses())
            {
                using var instance = (NSObject)Activator.CreateInstance(type);
                foreach (var property in type.GetProperties().Where(x => x.CanWrite && x.GetIndexParameters().Length == 0))
                {
                    var value = MakeAnotherValue(property, property.GetValue(instance));
                    if (value != null)
                    {
                        property.SetValue(instance, value);
                        Assert.That(property.GetValue(instance), Is.EqualTo(value), $"{type.Name}.{property.Name}");
                        count++;
                    }
                }
            }
        });

        Assert.That(count, Is.GreaterThan(350));
    }

    private static Type[] FindClasses()
    {
        return typeof(Device).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(NSObject))).ToArray();
    }

    // Metal itself crashes on the members of a handle that was not made from a shared object.
    private static Type[] FindCreatableClasses()
    {
        return FindClasses()
            .Where(type => type.GetConstructor(Type.EmptyTypes) != null && !type.Name.StartsWith("Shared", StringComparison.Ordinal))
            // Only its derived classes have the members.
            .Where(type => type != typeof(RenderPassAttachmentDescriptor))
            // The system makes no empty one of these.
            .Where(type => type != typeof(TensorExtents))
            .ToArray();
    }

    private static IEnumerable<string> FindMissingMessages(NSObject instance)
    {
        var nativeClass = GetClass(instance.NativePointer);
        for (var type = instance.GetType(); type != typeof(NSObject); type = type.BaseType)
        {
            var selectors = type.GetFields(BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
                .Where(field => field.Name.EndsWith("Selector", StringComparison.Ordinal));
            foreach (var field in selectors)
            {
                var selector = (nuint)field.GetValue(null);
                if (GetInstanceMethod(nativeClass, selector) == 0 && GetClassMethod(nativeClass, selector) == 0)
                {
                    yield return $"{instance.GetType().Name}: {Marshal.PtrToStringUTF8(GetName(selector))}";
                }
            }
        }
    }

    /// <summary>A value the property does not have yet; null for a type the test makes none of.</summary>
    private static object MakeAnotherValue(PropertyInfo property, object current)
    {
        var type = property.PropertyType;
        if (type.IsEnum)
        {
            return Enum.GetValues(type).Cast<object>().LastOrDefault(value => !value.Equals(current));
        }

        return current switch
        {
            bool isSet => !isSet,
            // A layer takes two or three drawables only.
            ulong when property.Name == nameof(MetalLayer.MaximumDrawableCount) => 2ul,
            ulong count => count == 4 ? 8ul : 4ul,
            long => 3L,
            uint => 3u,
            float => 0.5f,
            double => 0.25,
            Size => new Size { Width = 3, Height = 5, Depth = 1 },
            CGSize => new CGSize { Width = 30, Height = 20 },
            NSRange => new NSRange { Location = 1, Length = 2 },
            BufferRange => new BufferRange { BufferAddress = 64, Length = 128 },
            _ => type == typeof(string) ? "имя" : null
        };
    }

    [DllImport(RuntimePath, EntryPoint = "object_getClass", ExactSpelling = true)]
    private static extern nuint GetClass(nuint instance);

    [DllImport(RuntimePath, EntryPoint = "class_getInstanceMethod", ExactSpelling = true)]
    private static extern nuint GetInstanceMethod(nuint nativeClass, nuint selector);

    [DllImport(RuntimePath, EntryPoint = "class_getClassMethod", ExactSpelling = true)]
    private static extern nuint GetClassMethod(nuint nativeClass, nuint selector);

    [DllImport(RuntimePath, EntryPoint = "sel_getName", ExactSpelling = true)]
    private static extern nint GetName(nuint selector);
}
