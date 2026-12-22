using System.Diagnostics;

namespace Adamantium.WebGpu.Tests;

/// <summary>This machine's Edge or Chrome with one page open, out of sight and with a profile of its own.</summary>
internal sealed class PageBrowser : IDisposable
{
    private const string Chosen = "ADAMANTIUM_WEBGPU_TESTS_BROWSER";

    private readonly Process _process;
    private readonly string _profile;

    private PageBrowser(Process process, string profile)
    {
        _process = process;
        _profile = profile;
    }

    /// <summary>The browser's program, or null where there is none.</summary>
    public static string Find()
    {
        var chosen = Environment.GetEnvironmentVariable(Chosen);
        if (!string.IsNullOrEmpty(chosen)) return chosen;

        return Candidates().FirstOrDefault(File.Exists);
    }

    /// <summary>Opens <paramref name="address"/> in <paramref name="program"/>.</summary>
    public static PageBrowser Open(string program, string address)
    {
        var profile = Directory.CreateTempSubdirectory("adamantium-webgpu-").FullName;
        var start = new ProcessStartInfo(program) { RedirectStandardError = true, RedirectStandardOutput = true };
        string[] arguments =
        [
            "--headless=new", "--no-first-run", "--no-default-browser-check", "--disable-extensions", "--mute-audio",
            $"--user-data-dir={profile}", "--enable-unsafe-webgpu"
        ];
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        if (OperatingSystem.IsLinux())
        {
            // A build machine has no GPU: Chrome's own Vulkan on the CPU stands in.
            start.ArgumentList.Add("--no-sandbox");
            start.ArgumentList.Add("--enable-features=Vulkan");
            start.ArgumentList.Add("--use-webgpu-adapter=swiftshader");
        }

        start.ArgumentList.Add(address);
        var process = Process.Start(start);
        process.BeginErrorReadLine();
        process.BeginOutputReadLine();
        return new PageBrowser(process, profile);
    }

    public void Dispose()
    {
        _process.Kill(true);
        _process.WaitForExit();
        _process.Dispose();
        try
        {
            Directory.Delete(_profile, true);
        }
        catch (IOException)
        {
            // A file the browser's last process still held: the system's temporary folder is cleaned without it.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static IEnumerable<string> Candidates()
    {
        if (OperatingSystem.IsWindows())
        {
            foreach (var folder in new[] { "ProgramFiles(x86)", "ProgramFiles", "LocalAppData" })
            {
                var root = Environment.GetEnvironmentVariable(folder);
                if (root == null) continue;

                yield return Path.Combine(root, "Microsoft", "Edge", "Application", "msedge.exe");
                yield return Path.Combine(root, "Google", "Chrome", "Application", "chrome.exe");
            }
        }
        else if (OperatingSystem.IsMacOS())
        {
            yield return "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome";
            yield return "/Applications/Microsoft Edge.app/Contents/MacOS/Microsoft Edge";
        }
        else
        {
            yield return "/usr/bin/google-chrome";
            yield return "/usr/bin/microsoft-edge";
            yield return "/usr/bin/chromium";
        }
    }
}
