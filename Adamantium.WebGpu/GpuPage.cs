using System;
using System.IO;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace Adamantium.WebGpu;

/// <summary>The functions of the page's half of the binding.</summary>
internal static partial class GpuPage
{
    private const string Module = "Adamantium.WebGpu";

    private static int _attempts;

    /// <summary>Loads the page's half from <paramref name="address"/>, or from this assembly without one.</summary>
    public static async Task LoadAsync(string address)
    {
        address ??= AddressInAssembly();

        // The runtime remembers a module that failed by its name, so the name is given to one that has loaded already.
        using (await JSHost.ImportAsync($"{Module}.{++_attempts}", address))
        {
        }

        using (await JSHost.ImportAsync(Module, address))
        {
        }
    }

    [JSImport("execute", Module)]
    public static partial void Execute(int address, int length);

    [JSImport("executeAsync", Module)]
    public static partial Task<int> ExecuteAsync(int address, int length);

    [JSImport("getBoolean", Module)]
    public static partial bool GetBoolean(int id, string name);

    [JSImport("getNumber", Module)]
    public static partial double GetNumber(int id, string name);

    [JSImport("getText", Module)]
    public static partial string GetText(int id, string name);

    [JSImport("getEnum", Module)]
    public static partial int GetEnum(int id, string name, string type);

    [JSImport("callEnum", Module)]
    public static partial int CallEnum(int id, string name, string type);

    [JSImport("getObjects", Module)]
    public static partial int[] GetObjects(int id, string name);

    [JSImport("getNames", Module)]
    public static partial string[] GetNames(int id);

    [JSImport("hasName", Module)]
    public static partial bool HasName(int id, string type, int value);

    [JSImport("getTypeName", Module)]
    public static partial string GetTypeName(int id);

    [JSImport("getGpu", Module)]
    public static partial int GetGpu();

    [JSImport("addObject", Module)]
    public static partial int AddObject(JSObject value);

    [JSImport("findElement", Module)]
    public static partial int FindElement(string selector);

    [JSImport("getCanvasContext", Module)]
    public static partial int GetCanvasContext(int id);

    [JSImport("listenForErrors", Module)]
    public static partial void ListenForErrors(int id,
        [JSMarshalAs<JSType.Function<JSType.Number>>] Action<int> report);

    [JSImport("readMapped", Module)]
    public static partial void ReadMapped(int id, double offset, int address, int length);

    [JSImport("writeMapped", Module)]
    public static partial void WriteMapped(int id, double offset, int address, int length);

    private static string AddressInAssembly()
    {
        using var script = typeof(GpuPage).Assembly.GetManifestResourceStream("webgpu.js");
        using var copy = new MemoryStream();
        script.CopyTo(copy);
        return "data:text/javascript;base64," + Convert.ToBase64String(copy.GetBuffer(), 0, (int)copy.Length);
    }
}
