using System;
using NUnit.Framework;

namespace Adamantium.Metal.Tests;

/// <summary>This machine's Metal as the tests use it.</summary>
internal static class ThisMachinesMetal
{
    private const string NeedADevice = "ADAMANTIUM_METAL_TESTS_NEED_A_DEVICE";

    // The macOS whose headers the bindings are made from: an earlier one lacks some of their classes and members.
    private const int VersionOfHeaders = 27;

    /// <summary>The device of this machine. Where it has none of Metal 4 the test is ignored - or fails, where the
    /// environment says it has one.</summary>
    public static Device Open()
    {
        var device = OperatingSystem.IsMacOSVersionAtLeast(26) ? MetalNative.CreateSystemDefaultDevice() : null;
        if (device != null && device.SupportsFamily(GPUFamily.Metal4))
        {
            return device;
        }

        device?.Dispose();
        const string reason = "no Metal 4 on this machine";
        if (Environment.GetEnvironmentVariable(NeedADevice) == "1")
        {
            Assert.Fail(reason);
        }

        Assert.Ignore(reason);
        return device;
    }

    /// <summary>The device, for a test that goes through all the bindings; ignored on a macOS older than they are.</summary>
    public static Device OpenWithAllOfTheHeaders()
    {
        if (OperatingSystem.IsMacOS() && !OperatingSystem.IsMacOSVersionAtLeast(VersionOfHeaders))
        {
            Assert.Ignore($"the bindings are of macOS {VersionOfHeaders}, and this one is older");
        }

        return Open();
    }
}
