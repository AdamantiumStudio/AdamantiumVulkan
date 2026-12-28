# AdamantiumVulkan

C# bindings to graphics APIs: Vulkan, generated from the Khronos registry, with hand-written wrappers over the generated
interop so that calling Vulkan reads as C# rather than as marshalling; and WebGPU, for .NET in the browser.

The Vulkan bindings come from `vk.xml` and `video.xml` - the registry Khronos publishes as the specification's own
machine-readable form - so extensions, aliases, enum extensions and the structure chains arrive as the registry
defines them rather than as a parse of the headers happened to see them.

The WebGPU bindings come from `webgpu.idl`, the WebIDL the W3C publishes with the specification.

[QuantumBinding](https://github.com/AdamantiumStudio/QuantumBinding) generates all the bindings. Slang and SPIRV-Cross
have no registry to read from, so it reads their C headers, through Clang's own front end rather than a bespoke parser:
macros, bitfields, anonymous unions and platform conditionals mean there what they mean to a C compiler.

`Adamantium.Metal` holds bindings to Metal 4 and MetalFX, made by QuantumBinding from the headers of
Apple's SDK: classes over the Objective-C objects, for Apple silicon. The headers are those of macOS 27: a call that is
new in it ends the process on macOS 26.

These packages are what the [Adamantium](https://github.com/AdamantiumStudio/AdamantiumEngine) engine is built on, but they
carry no dependency on it and can be used on their own.

## Packages

| Package | What it is |
|---|---|
| [`Adamantium.Vulkan`](https://www.nuget.org/packages/Adamantium.Vulkan) | The bindings themselves: structures, handles, enums and commands; window surfaces on Win32, Wayland and Metal - every Apple platform |
| [`Adamantium.Vulkan.Loader`](https://www.nuget.org/packages/Adamantium.Vulkan.Loader) | Finds the Vulkan loader at run time and resolves its entry points |
| [`Adamantium.Vulkan.Slang`](https://www.nuget.org/packages/Adamantium.Vulkan.Slang) | Bindings to the Slang shader compiler, shipping the compiler itself and its language server, `slangd` |
| [`Adamantium.Vulkan.Spirv`](https://www.nuget.org/packages/Adamantium.Vulkan.Spirv) | Bindings to SPIRV-Cross, for reading back what a compiled shader declares |
| [`Adamantium.Vulkan.ShaderObjectLayer`](https://www.nuget.org/packages/Adamantium.Vulkan.ShaderObjectLayer) | Khronos' `VK_LAYER_KHRONOS_shader_object` for Windows x64, Linux x64 and macOS arm64, copied beside the application under `vulkan/layers/<rid>/`: shader objects on a driver without them |
| [`Adamantium.Metal`](https://www.nuget.org/packages/Adamantium.Metal) | Bindings to Metal 4 and MetalFX for Apple silicon |
| [`Adamantium.WebGpu`](https://www.nuget.org/packages/Adamantium.WebGpu) | Bindings to WebGPU for .NET in the browser |

```
dotnet add package Adamantium.Vulkan
dotnet add package Adamantium.Vulkan.Loader
```

## WebGPU

WebGPU in a browser is reached from JavaScript alone, so `Adamantium.WebGpu` has two halves, both generated: the classes
a C# program uses, and a script that makes the calls. What C# calls is written into memory and made by the script in one
go when a queue is submitted to, so a frame does not cross into JavaScript for each draw. Writing leaves no garbage:
arrays go in as spans and memory, and what a frame makes many of is a structure. The script comes inside the assembly.

```csharp
var gpu = await Gpu.OpenAsync();                    // null where the browser has no WebGPU
var adapter = await gpu.RequestAdapterAsync();      // null where it has no graphics card to give
var device = await adapter.RequestDeviceAsync();
var context = gpu.GetCanvasContext(gpu.FindElement("#canvas"));
context.Configure(new GpuCanvasConfiguration { Device = device, Format = gpu.GetPreferredCanvasFormat() });

using var frame = context.GetCurrentTexture();
var encoder = device.CreateCommandEncoder();
var pass = encoder.BeginRenderPass(new GpuRenderPassDescriptor
{
    ColorAttachments = new GpuRenderPassColorAttachment?[]
    {
        new GpuRenderPassColorAttachment
        {
            View = frame, ClearValue = new GpuColor(0, 0, 0, 1), LoadOp = GpuLoadOp.Clear, StoreOp = GpuStoreOp.Store
        }
    }
});
pass.SetPipeline(pipeline);
pass.Draw(3);
pass.End();
device.Queue.Submit(encoder.Finish());
```

Names are the specification's own, `GPUBuffer` being `GpuBuffer` and `createBuffer` `CreateBuffer`. An object the page
holds is let go of with `Dispose`, which also frees the GPU memory of a buffer, a texture or a query set at once; the
texture of a canvas is freed by the canvas. An encoder that ended and a command buffer that was submitted let go of
themselves. It runs on the page's main thread, for an application of the `Microsoft.NET.Sdk.WebAssembly` SDK.

## Requirements

- **.NET 11** or later. The shader packages target `netstandard2.0` only: the engine's source generators load them to
  compile shaders inside the C# compiler, which takes `netstandard2.0` alone.
- **x64** on Windows and Linux, **arm64** on a Mac and an iPad. Metal is for Apple silicon only.
- **A Vulkan driver** on the machine at run time. No SDK is needed to build: the loader resolves the driver's own
  library, and the Slang package carries the shader compiler with it - and `slangd`, which an editor starts from the
  application's folder for completion, hover and definitions in shaders.

## Why the loader is a separate package

`Adamantium.Vulkan.Loader` resolves Vulkan at run time instead of linking an import library at build time. An
application therefore binds to whichever Vulkan the machine actually has, and a machine without one fails with an
error you can catch rather than refusing to start.

## Third-party binaries

The Slang, SPIRV-Cross and shader-object layer packages ship compiled binaries of projects that are not ours - among them the Slang
compiler (Apache-2.0 with the LLVM exception, itself carrying glslang, SPIRV-Tools, LLVM, mimalloc and lz4),
SPIRV-Cross, SPIRV-Tools and Vulkan-ExtensionLayer's shader-object layer (Apache-2.0, Khronos). Every one of those licences is permissive, and the notices travel
with the binaries in
[THIRD-PARTY-NOTICES.md](https://github.com/AdamantiumStudio/AdamantiumVulkan/blob/master/THIRD-PARTY-NOTICES.md).

Nothing here derives from the Vulkan logo or any other Khronos trademark.

## Building from source

```
git clone https://github.com/AdamantiumStudio/AdamantiumVulkan
cd AdamantiumVulkan
dotnet build AdamantiumVulkan.sln -c Release
```

**Regenerating the bindings** is only needed when the Vulkan registry moves. `Adamantium.Vulkan.Generator` takes
QuantumBinding from its source when it is checked out beside this repository (`../QuantumBinding`), otherwise from
the `QuantumBinding.Generator` package, and the SPIR-V headers from the Vulkan SDK that
`VULKAN_SDK` points at. It reads `vk.xml` and `video.xml` from the current directory, so run it from its own:

```
cd Adamantium.Vulkan.Generator
dotnet run -c Release
```

The WebGPU bindings are regenerated the same way in `Adamantium.WebGpu.Generator`, from a newer
[`webgpu.idl`](https://gpuweb.github.io/gpuweb/webgpu.idl) put in its folder; that needs no SDK. Their tests draw
in this machine's Edge or Chrome, with no window shown, and are ignored where there is neither.

`Adamantium.Metal.Generator` is run the same way, on a Mac with Xcode: it reads the headers of the macOS SDK that `xcrun`
names.

## Status

In use, and under active development alongside the engine that depends on it. The API follows the Vulkan registry, so
it changes when the registry does.

## Licence

[Apache-2.0](https://github.com/AdamantiumStudio/AdamantiumVulkan/blob/master/LICENSE).
