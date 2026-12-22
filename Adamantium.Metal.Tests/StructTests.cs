using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using NUnit.Framework;

namespace Adamantium.Metal.Tests;

/// <summary>The structs are laid out as clang lays out the headers' ones: no device needed.</summary>
[TestFixture]
public class StructTests
{
    [TestCaseSource(nameof(ReadLayouts))]
    public void AStruct_IsLaidOutAsInTheHeaders(string name, int[] sizeAndOffsets)
    {
        var type = typeof(Device).Assembly.GetType($"Adamantium.Metal.{name}", true);
        var offsets = type.GetFields(BindingFlags.Public | BindingFlags.Instance)
            .Select(field => (int)Marshal.OffsetOf(type, field.Name))
            .Prepend(Marshal.SizeOf(type));

        Assert.That(offsets, Is.EqualTo(sizeAndOffsets));
    }

    [Test]
    public void EveryStruct_IsCompared()
    {
        var structs = typeof(Device).Assembly.GetTypes()
            .Where(type => type.IsValueType && !type.IsEnum && !type.IsNested && type.Namespace == "Adamantium.Metal")
            .Select(type => type.Name);

        Assert.That(structs, Is.EquivalentTo(ReadLayouts().Select(layout => layout.Arguments[0])));
    }

    private static IEnumerable<TestCaseData> ReadLayouts()
    {
        using var stream = typeof(StructTests).Assembly.GetManifestResourceStream("Adamantium.Metal.Tests.StructLayouts.txt");
        using var reader = new StreamReader(stream);
        foreach (var line in reader.ReadToEnd().Split('\n').Where(line => line.Length > 0))
        {
            var words = line.Split(' ');
            yield return new TestCaseData(words[0], words.Skip(1).Select(int.Parse).ToArray()).SetArgDisplayNames(words[0]);
        }
    }
}
