using System.Runtime.InteropServices.JavaScript;

namespace Adamantium.WebGpu;

/// <summary>An object of the page itself that WebGPU takes: a canvas, a picture, a video.</summary>
public sealed class GpuPageObject : GpuObject
{
    internal GpuPageObject(GpuCommandStream commands) : base(commands)
    {
    }

    internal GpuPageObject(GpuCommandStream commands, int id) : base(commands, id)
    {
    }

    internal GpuPageObject(GpuCommandStream commands, JSObject value) : base(commands, GpuPage.AddObject(value))
    {
    }
}
