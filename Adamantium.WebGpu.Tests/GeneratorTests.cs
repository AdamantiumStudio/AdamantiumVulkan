using Adamantium.WebGpu.Generator;
using Adamantium.WebGpu.Generator.AST;
using Adamantium.WebGpu.Generator.Extensions;
using Adamantium.WebGpu.Generator.Parser;
using Adamantium.WebGpu.Generator.Parser.Schema;
using Adamantium.WebGpu.Generator.Processors;
using NUnit.Framework;
using QuantumBinding.Generator;
using QuantumBinding.Generator.AST;

namespace Adamantium.WebGpu.Tests;

/// <summary>The generator reads WebIDL as it is, and the files in the repository are what it writes now.</summary>
[TestFixture]
public class GeneratorTests
{
    [Test]
    public void TheFilesOfTheBinding_AreWhatTheGeneratorWrites()
    {
        var folder = TestContext.CurrentContext.TestDirectory;
        var now = Path.Combine(folder, "GeneratedNow");

        new WebGpuBindingGenerator(now).Run();

        var written = ReadFiles(Path.Combine(folder, "Generated"));
        var expected = ReadFiles(now);
        Assert.That(written.Keys, Is.EquivalentTo(expected.Keys));
        foreach (var (name, text) in expected) Assert.That(written[name], Is.EqualTo(text), name);
    }

    [TestCase("rgba8unorm-srgb", "Rgba8UnormSrgb")]
    [TestCase("float32x2", "Float32x2")]
    [TestCase("unorm10-10-10-2", "Unorm10_10_10_2")]
    [TestCase("astc-4x4-unorm", "Astc4x4Unorm")]
    [TestCase("2d-array", "Dimension2DArray")]
    [TestCase("one-minus-src1-alpha", "OneMinusSrc1Alpha")]
    public void AnEnumValue_ReadsAsOneOfCSharp(string value, string name)
    {
        Assert.That(EnumItemNamesPass.NameOf(value), Is.EqualTo(name));
    }

    [Test]
    public void TypesInsideTypes_AreReadWhole()
    {
        var document = new IdlDocument();
        WebIdlReader.Read("""
            // A comment.
            dictionary Limits : Base {
                record<DOMString, (GPUSize64 or undefined)> values = {};
                required sequence<(Texture or sequence<View?>)?> views;
                [Clamp] unsigned long long count = 0x10;
            };
            """, document);

        var limits = document.Dictionaries["Limits"];
        Assert.Multiple(() =>
        {
            Assert.That(limits.Base, Is.EqualTo("Base"));
            Assert.That(limits.Members.Select(member => member.Type.ToString()), Is.EqualTo(new[]
            {
                "record<DOMString, (GPUSize64 or undefined)>", "sequence<(Texture or sequence<View?>)?>",
                "unsigned long long"
            }));
            Assert.That(limits.Members.Select(member => member.Default), Is.EqualTo(new[] { "{}", null, "0x10" }));
            Assert.That(limits.Members.Select(member => member.IsRequired), Is.EqualTo(new[] { false, true, false }));
        });
    }

    [Test]
    public void WhatIsNotWebIdl_IsToldWithItsLine()
    {
        const string text = "enum A {\n  \"a\",\n  b\n};";

        var error = Assert.Throws<FormatException>(() => WebIdlReader.Read(text, new IdlDocument()));

        Assert.That(error.Message, Does.StartWith("Line 3: 'b'"));
    }

    [Test]
    public void ATypeThatIsNotDescribed_StopsTheParser()
    {
        var error = Assert.Throws<FormatException>(() => Parse("dictionary A { VideoColorPrimaries primaries; };"));

        Assert.That(error.Message, Does.StartWith("VideoColorPrimaries is not described"));
    }

    [Test]
    public void AMixin_IsIncludedBeforeItsInterfaceIsDefined()
    {
        var unit = Parse("""
                         A includes M;
                         interface mixin M { attribute DOMString label; };
                         interface A { };
                         """);

        var declared = (WebClass)unit.Classes.Single(item => item.Name == "A");
        Assert.That(declared.Mixins.Single().Properties.Single().Name, Is.EqualTo("label"));
    }

    private static TranslationUnit Parse(string text)
    {
        var context = TestContext.CurrentContext;
        var file = Path.Combine(context.WorkDirectory, context.Test.Name + ".idl");
        File.WriteAllText(file, text);
        var settings = new WebIdlParserSettings { Specification = "" };
        var unit = new TranslationUnit(file, new Module("test") { OutputNamespace = "Test" });
        new WebIdlParser(settings).Parse(unit, file);
        return unit;
    }

    private static Dictionary<string, string> ReadFiles(string folder) =>
        Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToDictionary(
            file => Path.GetRelativePath(folder, file), file => File.ReadAllText(file).ReplaceLineEndings("\n"));
}
