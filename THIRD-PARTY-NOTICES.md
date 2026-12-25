# Third-party notices

This repository **redistributes compiled binaries of other people's projects** alongside its own code. That is
permitted by their licences — all of them permissive — on one condition: the notices travel with the binaries. This
file is that notice.

Listed here is what ships in the repository as a build output of someone else. Packages consumed through NuGet are
not listed: those carry their own licences with them and are not redistributed here.

**On versions.** These binaries were taken from upstream release builds, and the repository does not record which
build each came from. Where a filename carries a version it is named below; otherwise treat the entry as covering
whatever build is committed. This is worth fixing — see the note at the end.

---

## Slang — shader compiler

**Where:** `Adamantium.Vulkan.Slang/runtimes/` — `win-x64/native/`: `slang.dll`, `slang-compiler.dll`,
`slang-glslang.dll`, `slangd.exe`; `linux-x64/native/`: `libslang-compiler.so.0.2026.24.2`, `libslang-glslang-2026.24.2.so`,
`slangd`; `osx-arm64/native/`: `libslang-compiler.0.2026.24.2.dylib`, `libslang-glslang-2026.24.2.dylib`, `slangd`.
Slang 2026.24.2, from the archives of its GitHub release `v2026.24.2`: `windows-x86_64`, `linux-x86_64` and
`macos-aarch64`, the last built for macOS 26. `slang-c-shared.dll`, `libslang-c-shared.so` and `libslang-c-shared.dylib`
beside them are this repository's own shim (`native/`), not Slang's.

The compiler that turns this engine's shaders into SPIR-V. Shipped so that building shaders needs no Vulkan SDK
installed.

Slang is licensed under the **Apache License 2.0 with LLVM exception**. The Apache-2.0 text is in `LICENSE` at the
root of this repository; the LLVM exception adds to it:

```
---- LLVM Exceptions to the Apache 2.0 License ----

As an exception, if, as a result of your compiling your source code, portions
of this Software are embedded into an Object form of such source code, you
may redistribute such embedded portions in such Object form without complying
with the conditions of Sections 4(a), 4(b) and 4(d) of the License.

In addition, if you combine or link compiled forms of this Software with
software that is licensed under the GPLv2 ("Combined Software") and if a
court of competent jurisdiction determines that the patent provision (Section
3), the indemnity provision (Section 9) or other Section of the License
conflicts with the conditions of the GPLv2, you may retroactively and
prospectively choose to deem waived or otherwise exclude such Section(s) of
the License, but only in their entirety and only with respect to the Combined
Software.
```

**Slang bundles further projects inside these binaries**, each under its own licence — among them glslang (BSD),
SPIRV-Tools (Apache-2.0), SPIRV-Headers (modified MIT), LLVM (Apache-2.0 with LLVM exception), mimalloc (MIT) and
lz4 (BSD). `slang-glslang.dll` is glslang as Slang ships it. The authoritative and complete list is the `LICENSE`
file of the Slang release these binaries came from.

Upstream: https://github.com/shader-slang/slang

---

## SPIRV-Cross — SPIR-V reflection and cross-compilation

**Where:** `Adamantium.Vulkan.Spirv/runtimes/` — `win-x64/native/spirv-cross-c-shared.dll` and
`linux-x64/native/libspirv-cross-c-shared.so`, both from Vulkan SDK 1.4.363.0 (the Linux build names version 0.68.0);
`osx-arm64/native/libspirv-cross-c-shared.dylib`, version 0.68.0 from Vulkan SDK 1.4.363.1 (the arm64 slice of its
universal binary); `ios-arm64/native/libspirv-cross-c-shared.dylib`, version 0.68.0 built from the source at the tag
`vulkan-sdk-1.4.363.0` by `Adamantium.Vulkan.Spirv/native/build-ios.sh`

Used to read back what a compiled shader declares, so the engine can bind resources by what the shader actually asks
for rather than by a hand-kept table.

A Khronos Group project, licensed under the **Apache License 2.0** — text in `LICENSE` at the root of this
repository.

Upstream: https://github.com/KhronosGroup/SPIRV-Cross

---

## SPIRV-Tools

**Where:** `Adamantium.Vulkan.SpirvTools/SPIRV-Tools-shared.dll`

Assembly, disassembly, validation and optimisation of SPIR-V modules.

A Khronos Group project, licensed under the **Apache License 2.0** — text in `LICENSE` at the root of this
repository.

Upstream: https://github.com/KhronosGroup/SPIRV-Tools

---

## Vulkan-ExtensionLayer — VK_LAYER_KHRONOS_shader_object

**Where:** the `Adamantium.Vulkan.ShaderObjectLayer` package, `layers/<rid>/` — `win-x64/VkLayer_khronos_shader_object.dll`,
`linux-x64/libVkLayer_khronos_shader_object.so`, `osx-arm64/libVkLayer_khronos_shader_object.dylib`, each with its
manifest `VkLayer_khronos_shader_object.json`. Not committed: CI builds them from the tag `vulkan-sdk-1.4.363.0`
(`native/build.sh`, `native/build.ps1`) and the publish workflow packs what it built.

**Modified:** the build applies `native/*.patch` to the source first. `shader-object-empty-mapping.patch` changes
`layers/shader_object/shader_object.cpp` so that a pipeline stage carries the descriptor-heap mapping info only when the
shader has mappings; each patch's header says what it changes and why.

Gives `VK_EXT_shader_object` to a driver that does not have it - Intel Arc on Windows, KosmicKrisp on macOS - by making
the pipelines itself; on a driver that has it, the layer stands aside.

A Khronos Group project, licensed under the **Apache License 2.0** — text in `LICENSE` at the root of this
repository.

Upstream: https://github.com/KhronosGroup/Vulkan-ExtensionLayer

---

## WebGPU — the specification's WebIDL

**Where:** `Adamantium.WebGpu.Generator/webgpu.idl`, as published at https://gpuweb.github.io/gpuweb/webgpu.idl on
22 December 2026, and `Adamantium.WebGpu/Generated/`, which the generator writes from it.

This software includes material copied from or derived from WebGPU, https://www.w3.org/TR/webgpu/. Copyright © 2026
World Wide Web Consortium. https://www.w3.org/copyright/software-license-2023/

```
By obtaining and/or copying this work, you (the licensee) agree that you have read, understood, and will comply with the
following terms and conditions.

Permission to copy, modify, and distribute this work, with or without modification, for any purpose and without fee or
royalty is hereby granted, provided that you include the following on ALL copies of the work or portions thereof,
including modifications:

- The full text of this NOTICE in a location viewable to users of the redistributed or derivative work.
- Any pre-existing intellectual property disclaimers, notices, or terms and conditions. If none exist, the W3C software
  and document short notice should be included.
- Notice of any changes or modifications, through a copyright statement on the new code or document such as "This
  software or document includes material copied from or derived from [title and URI of the W3C document]. Copyright ©
  [$year-of-document] World Wide Web Consortium. https://www.w3.org/copyright/software-license-2023/"

THIS WORK IS PROVIDED "AS IS," AND COPYRIGHT HOLDERS MAKE NO REPRESENTATIONS OR WARRANTIES, EXPRESS OR IMPLIED,
INCLUDING BUT NOT LIMITED TO, WARRANTIES OF MERCHANTABILITY OR FITNESS FOR ANY PARTICULAR PURPOSE OR THAT THE USE OF THE
SOFTWARE OR DOCUMENT WILL NOT INFRINGE ANY THIRD PARTY PATENTS, COPYRIGHTS, TRADEMARKS OR OTHER RIGHTS.

COPYRIGHT HOLDERS WILL NOT BE LIABLE FOR ANY DIRECT, INDIRECT, SPECIAL OR CONSEQUENTIAL DAMAGES ARISING OUT OF ANY USE OF
THE SOFTWARE OR DOCUMENT.

The name and trademarks of copyright holders may NOT be used in advertising or publicity pertaining to the work without
specific, written prior permission. Title to copyright in this work will at all times remain with copyright holders.
```

---

## Worth fixing

Committing other people's binaries is what makes this file necessary. The Slang, SPIRV-Cross and SPIRV-Tools
binaries are genuinely redistributed — they ship so that building needs no Vulkan SDK, which is a deliberate and good
property. They should stay, but the upstream release version of each ought to be recorded next to them, so this file
can name it.
