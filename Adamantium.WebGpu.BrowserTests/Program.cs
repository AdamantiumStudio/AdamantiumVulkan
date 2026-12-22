using System.Reflection;
using System.Runtime.InteropServices.JavaScript;

namespace Adamantium.WebGpu.BrowserTests;

/// <summary>Runs every check of <see cref="Checks"/> and reports each to the server the page came from: an empty text
/// for one that passed, what went wrong for one that did not.</summary>
internal static class Program
{
    private static async Task Main()
    {
        using var server = new HttpClient();
        server.BaseAddress = new Uri(PageAddress.Read());
        try
        {
            await RunAsync(Report);
        }
        catch (Exception error)
        {
            await Report("Page", error.ToString());
        }

        Task Report(string name, string text) => server.PostAsync($"report/{name}", new StringContent(text));
    }

    private static async Task RunAsync(Func<string, string, Task> report)
    {
        await report("AfterAScriptThatIsNotThere_AnotherIsLoaded", await OpenFromAWrongAddressAsync());
        var gpu = await Gpu.OpenAsync();
        var adapter = gpu == null ? null : await gpu.RequestAdapterAsync();
        if (adapter == null)
        {
            await report("NoAdapter", gpu == null ? "The browser has no WebGPU." : "WebGPU has no adapter.");
            return;
        }

        foreach (var check in typeof(Checks).GetMethods(BindingFlags.Public | BindingFlags.Instance |
                                                        BindingFlags.DeclaredOnly))
        {
            var text = "";
            try
            {
                await using var checks = await Checks.OpenAsync(gpu);
                await (Task)check.Invoke(checks, null);
                await checks.ExpectNoErrorsAsync();
            }
            catch (Exception error)
            {
                text = (error as TargetInvocationException)?.InnerException?.ToString() ?? error.ToString();
            }

            await report(check.Name, text);
        }
    }

    private static async Task<string> OpenFromAWrongAddressAsync()
    {
        try
        {
            await Gpu.OpenAsync("/missing.js");
            return "A script that is not there was loaded.";
        }
        catch (JSException)
        {
        }

        try
        {
            using var gpu = await Gpu.OpenAsync();
            return "";
        }
        catch (JSException error)
        {
            return error.ToString();
        }
    }
}
