using Adamantium.WebGpu.Generator.Generation;
using Adamantium.WebGpu.Generator.Idl;
using NUnit.Framework;

namespace Adamantium.WebGpu.Tests;

/// <summary>The generator reads WebIDL as it is, and the files in the repository are what it writes now.</summary>
[TestFixture]
public class GeneratorTests
{
    [Test]
    public void TheFilesOfTheBinding_AreWhatTheGeneratorWrites()
    {
        var folder = Path.Combine(TestContext.CurrentContext.TestDirectory, "Generated");
        var written = Directory.EnumerateFiles(folder)
            .ToDictionary(Path.GetFileName, file => File.ReadAllText(file).ReplaceLineEndings("\n"));

        var expected = Binding.Generate(TestContext.CurrentContext.TestDirectory);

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
        Assert.That(Names.EnumValue(value), Is.EqualTo(name));
    }

    [Test]
    public void TypesInsideTypes_AreReadWhole()
    {
        var document = new IdlDocument();
        IdlParser.Read("""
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

        var error = Assert.Throws<FormatException>(() => IdlParser.Read(text, new IdlDocument()));

        Assert.That(error.Message, Does.StartWith("Line 3: 'b'"));
    }
}
