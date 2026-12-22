using System;

namespace Adamantium.WebGpu;

public sealed partial class GpuBuffer
{
    /// <summary>Copies the mapped bytes from <paramref name="offset"/> on into <paramref name="target"/>.</summary>
    public unsafe void ReadMappedRange(Span<byte> target, ulong offset = 0)
    {
        var id = Commands.Reach(this);
        fixed (byte* pinned = target) GpuPage.ReadMapped(id, offset, (int)pinned, target.Length);
    }

    /// <summary>Copies <paramref name="source"/> into the mapped bytes from <paramref name="offset"/> on.</summary>
    public unsafe void WriteMappedRange(ReadOnlySpan<byte> source, ulong offset = 0)
    {
        var id = Commands.Reach(this);
        fixed (byte* pinned = source) GpuPage.WriteMapped(id, offset, (int)pinned, source.Length);
    }
}
