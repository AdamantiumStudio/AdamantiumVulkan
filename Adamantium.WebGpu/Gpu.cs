using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace Adamantium.WebGpu;

public sealed partial class Gpu
{
    private static Task<GpuCommandStream> _loading;

    /// <summary>The page's WebGPU, or null where the browser has none. The page's half of the binding comes from the
    /// assembly, or from <paramref name="scriptAddress"/> where the page's policy allows no data: script.</summary>
    public static async Task<Gpu> OpenAsync(string scriptAddress = null)
    {
        // The page has one half however often it is opened: every object is one of its.
        var commands = await (_loading ??= LoadAsync(scriptAddress));
        var id = GpuPage.GetGpu();
        return id == 0 ? null : new Gpu(commands, id);
    }

    /// <summary>What WebGPU draws into <paramref name="canvas"/> with.</summary>
    public GpuCanvasContext GetCanvasContext(GpuPageObject canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var id = GpuPage.GetCanvasContext(Commands.Reach(canvas));
        return id == 0
            ? throw new InvalidOperationException("The canvas is drawn into with something other than WebGPU already.")
            : new GpuCanvasContext(Commands, id);
    }

    /// <summary>The element of the page <paramref name="selector"/> finds first, or null.</summary>
    public GpuPageObject FindElement(string selector)
    {
        var id = GpuPage.FindElement(selector);
        return id == 0 ? null : new GpuPageObject(Commands, id);
    }

    /// <summary>An object of the page for WebGPU to take: a canvas, a picture, a video.</summary>
    public GpuPageObject Wrap(JSObject value) => new(Commands, value);

    /// <summary>Has the page make the calls written so far. Submitting to a queue does it by itself.</summary>
    public void Flush() => Commands.Flush();

    private static async Task<GpuCommandStream> LoadAsync(string scriptAddress)
    {
        try
        {
            await GpuPage.LoadAsync(scriptAddress);
        }
        catch
        {
            _loading = null;
            throw;
        }

        return new GpuCommandStream();
    }
}
