using Adamantium.WebGpu.Generator.Generation;

namespace Adamantium.WebGpu.Generator;

/// <summary>Writes the binding into the folder given, by default Adamantium.WebGpu/Generated beside this one.</summary>
internal static class Program
{
    private static void Main(string[] arguments)
    {
        var target = Path.GetFullPath(arguments.Length > 0 ? arguments[0] : "../Adamantium.WebGpu/Generated");
        var files = Binding.Generate(AppContext.BaseDirectory);
        Directory.CreateDirectory(target);
        foreach (var old in Directory.EnumerateFiles(target).Where(file => !files.ContainsKey(Path.GetFileName(file))))
        {
            File.Delete(old);
        }

        foreach (var (name, text) in files) File.WriteAllText(Path.Combine(target, name), text);
        Console.WriteLine($"{files.Count} files written to {target}");
    }
}
