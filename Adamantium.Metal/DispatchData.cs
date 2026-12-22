using System;
using System.Runtime.InteropServices;

namespace Adamantium.Metal;

/// <summary>Bytes for Metal, such as those of a compiled shader library.</summary>
public unsafe partial class DispatchData
{
    /// <summary>Copies the bytes.</summary>
    public DispatchData(ReadOnlySpan<byte> bytes) : base(CreateInstance(bytes), true)
    {
    }

    private static nuint CreateInstance(ReadOnlySpan<byte> bytes)
    {
        fixed (byte* source = bytes)
        {
            // No destructor is the default one, which copies the bytes.
            return CreateData(source, (nuint)bytes.Length, 0, 0);
        }
    }

    [DllImport("/usr/lib/libSystem.B.dylib", EntryPoint = "dispatch_data_create", ExactSpelling = true)]
    private static extern nuint CreateData(byte* buffer, nuint size, nuint queue, nuint destructor);
}
