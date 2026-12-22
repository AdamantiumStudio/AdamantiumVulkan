using System.Runtime.InteropServices;

namespace Adamantium.WebGpu.BrowserTests;

/// <summary>What the binding must do in a browser, a public method each, on a device of its own.</summary>
public sealed class Checks : IAsyncDisposable
{
    private const uint Side = 64;

    private const string Triangle = """
        @vertex fn vertex(@builtin(vertex_index) index: u32) -> @builtin(position) vec4f {
            let corners = array(vec2f(0, 0.9), vec2f(-0.9, -0.9), vec2f(0.9, -0.9));
            return vec4f(corners[index], 0.5, 1);
        }
        @fragment fn fragment() -> @location(0) vec4f { return vec4f(0, 1, 0, 1); }
        """;

    private static readonly byte[] Green = [0, 255, 0, 255];
    private static readonly byte[] Blue = [0, 0, 255, 255];

    private readonly Gpu _gpu;
    private readonly GpuAdapter _adapter;
    private readonly GpuDevice _device;
    private readonly List<string> _errors = [];

    private Checks(Gpu gpu, GpuAdapter adapter, GpuDevice device)
    {
        _gpu = gpu;
        _adapter = adapter;
        _device = device;
        _device.UncapturedError += error => _errors.Add(error.Message);
    }

    public static async Task<Checks> OpenAsync(Gpu gpu)
    {
        // A device spends its adapter, so each check takes one of its own.
        var adapter = await gpu.RequestAdapterAsync();
        return new Checks(gpu, adapter, await adapter.RequestDeviceAsync());
    }

    ValueTask IAsyncDisposable.DisposeAsync()
    {
        _device.Destroy();
        _device.Dispose();
        _gpu.Flush();
        return ValueTask.CompletedTask;
    }

    internal async Task ExpectNoErrorsAsync()
    {
        await _device.Queue.OnSubmittedWorkDoneAsync();
        Expect(_errors.Count == 0, string.Join("\n", _errors));
    }

    public Task TheAdapter_TellsItsLimitsAndFeatures()
    {
        Expect(_adapter.Limits.MaxTextureDimension2D >= 8192, "a side of 8192 is the least there may be");
        Expect(_adapter.Limits.MaxBufferSize >= 256UL << 20, "256 MB is the least there may be");
        foreach (var feature in Enum.GetValues<GpuFeatureName>())
        {
            var isNamed = _adapter.Features.Names.Any(name => name.Replace("-", "")
                .Equals(feature.ToString(), StringComparison.OrdinalIgnoreCase));
            Expect(_adapter.Features.Contains(feature) == isNamed, feature.ToString());
        }

        return Task.CompletedTask;
    }

    public async Task Bytes_FewAndMany_ComeBackAsTheyWereWritten()
    {
        foreach (var length in new[] { 4, 1024, 1 << 20 })
        {
            var sent = new byte[length];
            new Random(length).NextBytes(sent);
            var buffer = _device.CreateBuffer(new GpuBufferDescriptor
            {
                Size = (ulong)length, Usage = GpuBufferUsage.CopyDst | GpuBufferUsage.CopySrc
            });
            _device.Queue.WriteBuffer(buffer, 0, sent);

            // Changed after it was given: what was given then is what must arrive.
            var given = (byte[])sent.Clone();
            Array.Clear(sent);
            var received = await ReadAsync(buffer, length);
            Expect(received.AsSpan().SequenceEqual(given), $"{length} bytes");
        }
    }

    public async Task ABufferMappedAtCreation_HoldsWhatWasWrittenIntoIt()
    {
        byte[] sent = [1, 2, 3, 4, 5, 6, 7, 8];
        var buffer = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = 16, Usage = GpuBufferUsage.CopySrc, MappedAtCreation = true
        });
        buffer.WriteMappedRange(sent, 8);
        buffer.Unmap();

        var received = await ReadAsync(buffer, 16);

        Expect(received.AsSpan(8).SequenceEqual(sent), "from the offset on");
        Expect(received.AsSpan(0, 8).IndexOfAnyExcept((byte)0) < 0, "zeros before it");
    }

    public async Task MappedBytes_AreReadAgain_AndFromAnyOffset()
    {
        var buffer = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = 32, Usage = GpuBufferUsage.CopyDst | GpuBufferUsage.MapRead
        });
        _device.Queue.WriteBuffer(buffer, 0, [.. Enumerable.Range(0, 32).Select(value => (byte)value)]);
        await buffer.MapAsync(GpuMapMode.Read, 8, 16);
        var some = new byte[3];
        var all = new byte[16];
        buffer.ReadMappedRange(some, 13);
        buffer.ReadMappedRange(all, 8);
        buffer.Unmap();
        Expect(some.AsSpan().SequenceEqual(new byte[] { 13, 14, 15 }), string.Join(", ", some));
        Expect(all[0] == 8 && all[15] == 23, string.Join(", ", all));

        // Mapped anew: the bytes of now, not of the mapping before.
        _device.Queue.WriteBuffer(buffer, 0, [100, 101, 102, 103]);
        await buffer.MapAsync(GpuMapMode.Read);
        buffer.ReadMappedRange(some);
        Expect(some[2] == 102, string.Join(", ", some));
    }

    public async Task ACallThatFails_TakesNoOtherWithIt()
    {
        var first = _device.CreateBuffer(new GpuBufferDescriptor { Size = 4, Usage = GpuBufferUsage.CopyDst });
        _gpu.Flush();
        _device.Queue.WriteBuffer(first, 0, [1, 2, 3]);
        first.Dispose();
        var second = CreateBuffer<uint>([7], GpuBufferUsage.CopySrc);
        try
        {
            _gpu.Flush();
            Expect(false, "three bytes were taken where four are needed");
        }
        catch (System.Runtime.InteropServices.JavaScript.JSException error)
        {
            Expect(error.Message.Contains("queueWriteBuffer"), error.Message);
        }

        Expect((await ReadAsync(second, 4))[0] == 7, "the buffer made after it, with the number of the first");
    }

    public Task WhatThePageFailedToMake_IsDisposedQuietly()
    {
        var queries = _device.CreateQuerySet(new GpuQuerySetDescriptor { Type = GpuQueryType.Timestamp, Count = 1 });
        try
        {
            _gpu.Flush();
            Expect(false, "timestamps were given by a device not asked for them");
        }
        catch (System.Runtime.InteropServices.JavaScript.JSException error)
        {
            Expect(error.Message.Contains("deviceCreateQuerySet"), error.Message);
        }

        queries.Dispose();
        _gpu.Flush();
        return Task.CompletedTask;
    }

    public Task Nothing_WhereSomethingMayBe_IsNothing()
    {
        var encoder = _device.CreateCommandEncoder();
        encoder.BeginRenderPass(PassInto(CreateTarget(), resolved: null)).End();
        _device.Queue.Submit(encoder.Finish());
        _device.Label = null;
        Expect(_device.Label == "", _device.Label);
        try
        {
            _device.Queue.Submit([null]);
            Expect(false, "no command buffer was taken for one");
        }
        catch (ArgumentNullException)
        {
        }

        return Task.CompletedTask;
    }

    public Task APropertyDisposed_IsGivenAnew_AndGoesWithItsOwner()
    {
        var queue = _device.Queue;
        queue.Dispose();
        Expect(!_device.Queue.IsDisposed, "the queue is there again");
        CreateBuffer<uint>([1], GpuBufferUsage.CopySrc);

        var limits = _adapter.Limits;
        _adapter.Dispose();
        Expect(limits.IsDisposed, "what the adapter gave went with it");
        return Task.CompletedTask;
    }

    public async Task ATriangle_IsDrawn()
    {
        var target = CreateTarget();
        var pipeline = CreatePipeline(Triangle, []);
        var encoder = _device.CreateCommandEncoder();
        var pass = encoder.BeginRenderPass(PassInto(target.CreateView()));
        pass.SetPipeline(pipeline);
        pass.Draw(3);
        pass.End();
        _device.Queue.Submit(encoder.Finish());

        var pixels = await ReadAsync(target);

        ExpectPixel(pixels, 32, 40, Green, "inside");
        ExpectPixel(pixels, 2, 2, Blue, "outside, the clear color");
    }

    public async Task WhatIsNotOptional_AndWhatIs_ReachThePipeline()
    {
        // Four samples, depth, blending and an index buffer: descriptors inside descriptors, most of them optional.
        var target = CreateTarget();
        var samples = CreateTarget(4);
        var depth = _device.CreateTexture(new GpuTextureDescriptor
        {
            Size = new GpuExtent3D(Side, Side), SampleCount = 4, Format = GpuTextureFormat.Depth24PlusStencil8,
            Usage = GpuTextureUsage.RenderAttachment
        });
        var module = _device.CreateShaderModule(new GpuShaderModuleDescriptor
        {
            Code = """
                @vertex fn vertex(@location(0) position: vec3f) -> @builtin(position) vec4f {
                    return vec4f(position, 1);
                }
                @fragment fn fragment(@builtin(position) position: vec4f) -> @location(0) vec4f {
                    return select(vec4f(1, 0, 0, 0.5), vec4f(0, 1, 0, 1), position.z > 0.6);
                }
                """
        });
        var pipeline = _device.CreateRenderPipeline(new GpuRenderPipelineDescriptor
        {
            Layout = GpuAutoLayoutMode.Auto,
            Vertex = new GpuVertexState
            {
                Module = module,
                Buffers = new[]
                {
                    new GpuVertexBufferLayout
                    {
                        ArrayStride = 12,
                        Attributes = new[]
                        {
                            new GpuVertexAttribute
                            {
                                Format = GpuVertexFormat.Float32x3, Offset = 0, ShaderLocation = 0
                            }
                        }
                    }
                }
            },
            Fragment = new GpuFragmentState
            {
                Module = module,
                Targets = new[]
                {
                    new GpuColorTargetState
                    {
                        Format = GpuTextureFormat.Rgba8Unorm,
                        Blend = new GpuBlendState
                        {
                            Color = new GpuBlendComponent
                            {
                                SrcFactor = GpuBlendFactor.SrcAlpha, DstFactor = GpuBlendFactor.OneMinusSrcAlpha
                            },
                            Alpha = new GpuBlendComponent()
                        }
                    }
                }
            },
            DepthStencil = new GpuDepthStencilState
            {
                Format = GpuTextureFormat.Depth24PlusStencil8, DepthWriteEnabled = true,
                DepthCompare = GpuCompareFunction.Greater
            },
            Multisample = new GpuMultisampleState { Count = 4 }
        });

        // A near and a far square of two triangles; of the reversed depth the second, at 0.7, wins over 0.3 after it.
        float[] vertices =
        [
            -1, -1, 0.7f, 1, -1, 0.7f, 1, 1, 0.7f, -1, 1, 0.7f,
            -1, -1, 0.3f, 1, -1, 0.3f, 1, 1, 0.3f, -1, 1, 0.3f
        ];
        ushort[] indices = [0, 1, 2, 0, 2, 3];
        var vertexBuffer = CreateBuffer<float>(vertices, GpuBufferUsage.Vertex);
        var indexBuffer = CreateBuffer<ushort>(indices, GpuBufferUsage.Index);
        var encoder = _device.CreateCommandEncoder();
        var descriptor = PassInto(samples.CreateView(), target);
        descriptor.DepthStencilAttachment = new GpuRenderPassDepthStencilAttachment
        {
            View = depth, DepthClearValue = 0, DepthLoadOp = GpuLoadOp.Clear, DepthStoreOp = GpuStoreOp.Discard,
            StencilLoadOp = GpuLoadOp.Clear, StencilStoreOp = GpuStoreOp.Discard
        };
        var pass = encoder.BeginRenderPass(descriptor);
        pass.SetPipeline(pipeline);
        pass.SetVertexBuffer(0, vertexBuffer);
        pass.SetIndexBuffer(indexBuffer, GpuIndexFormat.Uint16);
        pass.DrawIndexed(6);
        pass.DrawIndexed(6, 1, 0, 4);
        pass.End();
        _device.Queue.Submit(encoder.Finish());

        ExpectPixel(await ReadAsync(target), 32, 32, Green, "the nearer square, drawn first");
    }

    public async Task ADynamicOffset_ChoosesWhatTheShaderReads()
    {
        const int step = 256;
        var colors = new byte[step * 2];
        MemoryMarshal.Cast<byte, float>(colors)[0] = 1;
        MemoryMarshal.Cast<byte, float>(colors.AsSpan(step))[1] = 1;
        MemoryMarshal.Cast<byte, float>(colors.AsSpan(step))[3] = 1;
        var layout = _device.CreateBindGroupLayout(new GpuBindGroupLayoutDescriptor
        {
            Entries = new[]
            {
                new GpuBindGroupLayoutEntry
                {
                    Binding = 0, Visibility = GpuShaderStage.Fragment,
                    Buffer = new GpuBufferBindingLayout { HasDynamicOffset = true }
                }
            }
        });
        var group = _device.CreateBindGroup(new GpuBindGroupDescriptor
        {
            Layout = layout,
            Entries = new[]
            {
                new GpuBindGroupEntry
                {
                    Binding = 0,
                    Resource = new GpuBufferBinding
                    {
                        Buffer = CreateBuffer<byte>(colors, GpuBufferUsage.Uniform), Size = 16
                    }
                }
            }
        });
        var code = Triangle.Replace("vec4f(0, 1, 0, 1)", "color") +
                   "\n@group(0) @binding(0) var<uniform> color: vec4f;";
        var target = CreateTarget();
        var encoder = _device.CreateCommandEncoder();
        var pass = encoder.BeginRenderPass(PassInto(target));
        pass.SetPipeline(CreatePipeline(code, [layout]));
        pass.SetBindGroup(0, group, [step]);
        pass.Draw(3);
        pass.End();
        _device.Queue.Submit(encoder.Finish());

        ExpectPixel(await ReadAsync(target), 32, 40, Green, "the second color");
    }

    public async Task AComputeShader_WritesABuffer()
    {
        var numbers = CreateBuffer<uint>([1, 2, 3, 4], GpuBufferUsage.Storage | GpuBufferUsage.CopySrc);
        var module = _device.CreateShaderModule(new GpuShaderModuleDescriptor
        {
            Code = """
                override factor: u32 = 1;
                @group(0) @binding(0) var<storage, read_write> numbers: array<u32>;
                @compute @workgroup_size(4) fn main(@builtin(global_invocation_id) id: vec3u) {
                    numbers[id.x] *= factor;
                }
                """
        });
        var pipeline = await _device.CreateComputePipelineAsync(new GpuComputePipelineDescriptor
        {
            Layout = GpuAutoLayoutMode.Auto,
            Compute = new GpuProgrammableStage
            {
                Module = module, Constants = new Dictionary<string, double> { ["factor"] = 10 }
            }
        });
        var group = _device.CreateBindGroup(new GpuBindGroupDescriptor
        {
            Layout = pipeline.GetBindGroupLayout(0),
            Entries = new[] { new GpuBindGroupEntry { Binding = 0, Resource = numbers } }
        });
        var encoder = _device.CreateCommandEncoder();
        var pass = encoder.BeginComputePass();
        pass.SetPipeline(pipeline);
        pass.SetBindGroup(0, group);
        pass.DispatchWorkgroups(1);
        pass.End();
        _device.Queue.Submit(encoder.Finish());

        var received = MemoryMarshal.Cast<byte, uint>(await ReadAsync(numbers, 16)).ToArray();

        Expect(received.AsSpan().SequenceEqual([10u, 20u, 30u, 40u]), string.Join(", ", received));
    }

    public async Task ABundle_DrawsWhatWasRecordedIntoIt()
    {
        var recorder = _device.CreateRenderBundleEncoder(new GpuRenderBundleEncoderDescriptor
        {
            ColorFormats = new GpuTextureFormat?[] { GpuTextureFormat.Rgba8Unorm }
        });
        recorder.SetPipeline(CreatePipeline(Triangle, []));
        recorder.Draw(3);
        var bundle = recorder.Finish();
        var target = CreateTarget();
        var encoder = _device.CreateCommandEncoder();
        var pass = encoder.BeginRenderPass(PassInto(target));
        pass.ExecuteBundles(bundle);
        pass.End();
        _device.Queue.Submit(encoder.Finish());

        ExpectPixel(await ReadAsync(target), 32, 40, Green, "inside");
    }

    public async Task Texels_WrittenFromMemory_ComeBack()
    {
        var pixels = new byte[Side * Side * 4];
        new Random(5).NextBytes(pixels);
        var texture = CreateTarget();
        _device.Queue.WriteTexture(new GpuTexelCopyTextureInfo { Texture = texture }, pixels,
            new GpuTexelCopyBufferLayout { BytesPerRow = Side * 4 }, new GpuExtent3D(Side, Side));

        Expect((await ReadAsync(texture)).AsSpan().SequenceEqual(pixels), "every texel");
    }

    public Task WhatAnObjectIs_IsReadBackFromThePage()
    {
        foreach (var format in new[]
                 {
                     GpuTextureFormat.R8Unorm, GpuTextureFormat.Rgba8UnormSrgb, GpuTextureFormat.Bgra8Unorm,
                     GpuTextureFormat.Rgb10A2Unorm, GpuTextureFormat.Rgba16Float, GpuTextureFormat.Depth24PlusStencil8,
                     GpuTextureFormat.Depth32Float
                 })
        {
            var texture = _device.CreateTexture(new GpuTextureDescriptor
            {
                Label = "текстура 🎨", Size = new GpuExtent3D(8, 4, 6), Format = format, MipLevelCount = 2,
                Usage = GpuTextureUsage.TextureBinding | GpuTextureUsage.CopyDst
            });
            Expect(texture.Format == format, $"{format} came back as {texture.Format}");
            Expect(texture is { Width: 8, Height: 4, DepthOrArrayLayers: 6 }, "its size");
            Expect(texture is { MipLevelCount: 2, SampleCount: 1 }, "its levels and samples");
            Expect(texture.Dimension == GpuTextureDimension.Dimension2D, "its dimension");
            Expect(texture.Usage == (GpuTextureUsage.TextureBinding | GpuTextureUsage.CopyDst), "its usage");
            Expect(texture.Label == "текстура 🎨", texture.Label);
            texture.Label = "renamed";
            Expect(texture.Label == "renamed", texture.Label);
        }

        return Task.CompletedTask;
    }

    public async Task AWrongCall_IsToldByAnErrorScope()
    {
        _device.PushErrorScope(GpuErrorFilter.Validation);
        _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = 4, Usage = GpuBufferUsage.MapRead | GpuBufferUsage.Storage
        });
        var error = await _device.PopErrorScopeAsync();
        Expect(error is GpuValidationError && error.Message.Length > 0, $"{error?.GetType().Name}: {error?.Message}");

        _device.PushErrorScope(GpuErrorFilter.Validation);
        CreateBuffer<uint>([1], GpuBufferUsage.Storage);
        Expect(await _device.PopErrorScopeAsync() == null, "no error of a right call");
    }

    public async Task AnErrorOutsideAScope_IsRaisedByTheDevice()
    {
        _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = 4, Usage = GpuBufferUsage.MapRead | GpuBufferUsage.Storage
        });
        await _device.Queue.OnSubmittedWorkDoneAsync();
        await Task.Delay(50);

        Expect(_errors.Count == 1, $"{_errors.Count} errors");
        _errors.Clear();
    }

    public async Task AWrongShader_IsToldWithItsLine()
    {
        _device.PushErrorScope(GpuErrorFilter.Validation);
        const string code = "const a = 1;\nconst b = missing;";
        var module = _device.CreateShaderModule(new GpuShaderModuleDescriptor { Code = code });
        var information = await module.GetCompilationInfoAsync();
        await _device.PopErrorScopeAsync();

        var message = information.Messages.Single(item => item.Type == GpuCompilationMessageType.Error);
        Expect(message.LineNum == 2, $"line {message.LineNum}: {message.Message}");
    }

    public async Task ACallThatFailsWhileWritten_LeavesNothingBehind()
    {
        try
        {
            _device.CreateBindGroup(new GpuBindGroupDescriptor
            {
                Layout = _device.CreateBindGroupLayout(new GpuBindGroupLayoutDescriptor { Entries = default }),
                Entries = new[] { new GpuBindGroupEntry { Binding = 0, Resource = default } }
            });
            Expect(false, "a resource that is none was taken");
        }
        catch (ArgumentNullException)
        {
        }

        await ATriangle_IsDrawn();
    }

    public async Task ADisposedObject_IsRefused_AndItsNumberServesAnother()
    {
        var first = CreateBuffer<uint>([1], GpuBufferUsage.CopySrc);
        first.Dispose();
        first.Dispose();
        try
        {
            _device.Queue.WriteBuffer(first, 0, [1, 2, 3, 4]);
            Expect(false, "a disposed buffer was taken");
        }
        catch (ObjectDisposedException)
        {
        }

        var second = CreateBuffer<uint>([2], GpuBufferUsage.CopySrc);
        Expect((await ReadAsync(second, 4))[0] == 2, "the next buffer");
    }

    public async Task MemoryOnTheGpu_IsFreedByDisposing()
    {
        var target = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = Side * Side * 4, Usage = GpuBufferUsage.CopyDst | GpuBufferUsage.QueryResolve
        });
        var buffer = CreateBuffer<uint>([1], GpuBufferUsage.CopySrc);
        var texture = CreateTarget();
        var queries = _device.CreateQuerySet(new GpuQuerySetDescriptor { Type = GpuQueryType.Occlusion, Count = 1 });

        await ExpectFreedAsync("a buffer", buffer, encoder => encoder.CopyBufferToBuffer(buffer, 0, target, 0, 4));
        await ExpectFreedAsync("a texture", texture, encoder => encoder.CopyTextureToBuffer(
            new GpuTexelCopyTextureInfo { Texture = texture },
            new GpuTexelCopyBufferInfo { Buffer = target, BytesPerRow = Side * 4 }, new GpuExtent3D(Side, Side)));
        await ExpectFreedAsync("a query set", queries, encoder => encoder.ResolveQuerySet(queries, 0, 1, target, 0));
    }

    public Task CallsAndTheirLists_LeaveNoGarbage()
    {
        var buffer = CreateBuffer<byte>(new byte[256], GpuBufferUsage.Uniform);
        var entries = new GpuBindGroupEntry[8];
        var bindings = new GpuBindGroupLayoutEntry[entries.Length];
        for (var i = 0; i < bindings.Length; i++)
        {
            bindings[i] = new GpuBindGroupLayoutEntry
            {
                Binding = (uint)i, Visibility = GpuShaderStage.Fragment, Buffer = new GpuBufferBindingLayout()
            };
        }

        var full = new GpuBindGroupDescriptor
        {
            Layout = _device.CreateBindGroupLayout(new GpuBindGroupLayoutDescriptor { Entries = bindings }),
            Entries = entries
        };
        var empty = new GpuBindGroupDescriptor
        {
            Layout = _device.CreateBindGroupLayout(new GpuBindGroupLayoutDescriptor { Entries = default }),
            Entries = default
        };
        var pipeline = CreatePipeline(Triangle, default);
        var encoder = _device.CreateCommandEncoder();
        var pass = encoder.BeginRenderPass(PassInto(CreateTarget()));

        var draws = MeasureGarbage(() =>
        {
            pass.SetPipeline(pipeline);
            pass.SetViewport(0, 0, Side, Side, 0, 1);
            pass.Draw(3);
        });
        var alone = MeasureGarbage(() => _device.CreateBindGroup(empty));
        var filled = MeasureGarbage(() =>
        {
            for (var i = 0; i < entries.Length; i++)
            {
                entries[i] = new GpuBindGroupEntry
                {
                    Binding = (uint)i, Resource = new GpuBufferBinding { Buffer = buffer, Size = 16 }
                };
            }

            _device.CreateBindGroup(full);
        });

        pass.End();

        Expect(draws == 0, $"a draw leaves {draws} bytes");
        Expect(filled == alone, $"a group leaves {alone} bytes, one of {entries.Length} buffers {filled}");
        return Task.CompletedTask;
    }

    public async Task ACanvas_IsDrawnInto()
    {
        var context = _gpu.GetCanvasContext(_gpu.FindElement("#canvas"));
        var format = _gpu.GetPreferredCanvasFormat();
        Expect(format is GpuTextureFormat.Bgra8Unorm or GpuTextureFormat.Rgba8Unorm, format.ToString());
        context.Configure(new GpuCanvasConfiguration
        {
            Device = _device, Format = GpuTextureFormat.Rgba8Unorm,
            Usage = GpuTextureUsage.RenderAttachment | GpuTextureUsage.CopySrc
        });
        var shown = context.GetCurrentTexture();
        var encoder = _device.CreateCommandEncoder();
        encoder.BeginRenderPass(PassInto(shown)).End();
        var copy = CopyOut(encoder, shown);
        shown.Dispose();
        _device.Queue.Submit(encoder.Finish());

        ExpectPixel(await MapAsync(copy, (int)(Side * Side * 4)), 10, 10, Blue, "cleared, its texture let go of");
        context.Unconfigure();
        Expect(_gpu.FindElement("#missing") == null, "an element the page lacks");
    }

    public async Task ADestroyedDevice_SaysItIsLost()
    {
        var adapter = await _gpu.RequestAdapterAsync();
        var device = await adapter.RequestDeviceAsync();
        var lost = device.Lost;
        device.Destroy();
        _gpu.Flush();

        var information = await lost.WaitAsync(TimeSpan.FromSeconds(5));

        Expect(information.Reason == GpuDeviceLostReason.Destroyed, information.Reason.ToString());
    }

    private static void Expect(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException("Not so: " + what);
    }

    private static long MeasureGarbage(Action call)
    {
        const int times = 200;
        call();
        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < times; i++) call();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / times;
    }

    private async Task ExpectFreedAsync(string what, GpuObject used, Action<GpuCommandEncoder> use)
    {
        // WebGPU refuses commands that use what is destroyed by the time they are submitted, not what was let go of.
        var encoder = _device.CreateCommandEncoder();
        use(encoder);
        used.Dispose();
        _device.PushErrorScope(GpuErrorFilter.Validation);
        _device.Queue.Submit(encoder.Finish());
        using var error = await _device.PopErrorScopeAsync();
        Expect(error != null, $"{what} is freed");
    }

    private static void ExpectPixel(byte[] pixels, int x, int y, byte[] expected, string where)
    {
        var pixel = pixels.AsSpan((int)(y * Side + x) * 4, 4);
        Expect(pixel.SequenceEqual(expected), $"{where}: ({string.Join(", ", pixel.ToArray())})");
    }

    private static GpuRenderPassDescriptor PassInto(GpuTextureOrTextureView view, GpuTexture resolved = null) => new()
    {
        ColorAttachments = new GpuRenderPassColorAttachment?[]
        {
            new GpuRenderPassColorAttachment
            {
                View = view, ResolveTarget = resolved, ClearValue = new GpuColor(0, 0, 1, 1),
                LoadOp = GpuLoadOp.Clear, StoreOp = GpuStoreOp.Store
            }
        }
    };

    private GpuTexture CreateTarget(uint samples = 1) => _device.CreateTexture(new GpuTextureDescriptor
    {
        Size = new GpuExtent3D(Side, Side), SampleCount = samples, Format = GpuTextureFormat.Rgba8Unorm,
        Usage = samples > 1
            ? GpuTextureUsage.RenderAttachment
            : GpuTextureUsage.RenderAttachment | GpuTextureUsage.CopySrc | GpuTextureUsage.CopyDst
    });

    private GpuRenderPipeline CreatePipeline(string code, GpuBindGroupLayout[] layouts)
    {
        var module = _device.CreateShaderModule(new GpuShaderModuleDescriptor { Code = code });
        return _device.CreateRenderPipeline(new GpuRenderPipelineDescriptor
        {
            Layout = _device.CreatePipelineLayout(new GpuPipelineLayoutDescriptor { BindGroupLayouts = layouts }),
            Vertex = new GpuVertexState { Module = module, EntryPoint = "vertex" },
            Fragment = new GpuFragmentState
            {
                Module = module, EntryPoint = "fragment",
                Targets = new[] { new GpuColorTargetState { Format = GpuTextureFormat.Rgba8Unorm } }
            }
        });
    }

    private GpuBuffer CreateBuffer<T>(ReadOnlySpan<T> data, GpuBufferUsage usage) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(data);
        var buffer = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = (ulong)(bytes.Length + 3) / 4 * 4, Usage = usage | GpuBufferUsage.CopyDst
        });
        _device.Queue.WriteBuffer(buffer, 0, bytes);
        return buffer;
    }

    private GpuBuffer CopyOut(GpuCommandEncoder encoder, GpuTexture texture)
    {
        var copy = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = Side * Side * 4, Usage = GpuBufferUsage.CopyDst | GpuBufferUsage.MapRead
        });
        encoder.CopyTextureToBuffer(new GpuTexelCopyTextureInfo { Texture = texture },
            new GpuTexelCopyBufferInfo { Buffer = copy, BytesPerRow = Side * 4 }, new GpuExtent3D(Side, Side));
        return copy;
    }

    private async Task<byte[]> ReadAsync(GpuTexture texture)
    {
        var encoder = _device.CreateCommandEncoder();
        var copy = CopyOut(encoder, texture);
        _device.Queue.Submit(encoder.Finish());
        return await MapAsync(copy, (int)(Side * Side * 4));
    }

    private async Task<byte[]> ReadAsync(GpuBuffer buffer, int length)
    {
        var copy = _device.CreateBuffer(new GpuBufferDescriptor
        {
            Size = (ulong)length, Usage = GpuBufferUsage.CopyDst | GpuBufferUsage.MapRead
        });
        var encoder = _device.CreateCommandEncoder();
        encoder.CopyBufferToBuffer(buffer, 0, copy, 0, (ulong)length);
        _device.Queue.Submit(encoder.Finish());
        return await MapAsync(copy, length);
    }

    private static async Task<byte[]> MapAsync(GpuBuffer buffer, int length)
    {
        await buffer.MapAsync(GpuMapMode.Read);
        var bytes = new byte[length];
        buffer.ReadMappedRange(bytes);
        buffer.Unmap();
        buffer.Dispose();
        return bytes;
    }
}
