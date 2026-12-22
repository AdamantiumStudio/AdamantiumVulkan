using System.Runtime.InteropServices.JavaScript;

namespace Adamantium.WebGpu.BrowserTests;

/// <summary>Where the page was opened from.</summary>
internal static class PageAddress
{
    /// <summary>The address, with a slash at its end.</summary>
    public static string Read()
    {
        using var location = JSHost.GlobalThis.GetPropertyAsJSObject("location");
        return location.GetPropertyAsString("origin") + "/";
    }
}
