using System;

namespace Adamantium.WebGpu;

/// <summary>An object the page holds for C#. Disposing it lets the page forget it, and those it gave as its properties,
/// and frees at once what a buffer, a texture or a query set takes on the GPU; a canvas frees its texture itself.</summary>
public abstract class GpuObject : IDisposable
{
    private int _id;

    internal GpuObject(GpuCommandStream commands) : this(commands, commands.TakeId())
    {
    }

    internal GpuObject(GpuCommandStream commands, int id)
    {
        Commands = commands;
        _id = id;
    }

    public bool IsDisposed => _id == 0;

    internal bool IsBorrowed { get; init; }

    internal GpuCommandStream Commands { get; }

    internal int Id
    {
        get
        {
            ObjectDisposedException.ThrowIf(_id == 0, this);
            return _id;
        }
    }

    public void Dispose()
    {
        if (_id == 0) return;

        DisposeProperties();
        if (!IsBorrowed) FreeMemory();
        Commands.Release(this);
        _id = 0;
    }

    private protected virtual void FreeMemory()
    {
    }

    private protected virtual void DisposeProperties()
    {
    }
}
