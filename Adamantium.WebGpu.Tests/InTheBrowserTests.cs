using NUnit.Framework;

namespace Adamantium.WebGpu.Tests;

/// <summary>The checks of Adamantium.WebGpu.BrowserTests, all run by its page at one opening of a browser.</summary>
[TestFixture]
public class InTheBrowserTests
{
    private const string NeedABrowser = "ADAMANTIUM_WEBGPU_TESTS_NEED_A_BROWSER";

    private static readonly string[] Names =
    [
        "AfterAScriptThatIsNotThere_AnotherIsLoaded",
        "MappedBytes_AreReadAgain_AndFromAnyOffset",
        "ACallThatFails_TakesNoOtherWithIt",
        "WhatThePageFailedToMake_IsDisposedQuietly",
        "Nothing_WhereSomethingMayBe_IsNothing",
        "APropertyDisposed_IsGivenAnew_AndGoesWithItsOwner",
        "TheAdapter_TellsItsLimitsAndFeatures",
        "Bytes_FewAndMany_ComeBackAsTheyWereWritten",
        "ABufferMappedAtCreation_HoldsWhatWasWrittenIntoIt",
        "ATriangle_IsDrawn",
        "WhatIsNotOptional_AndWhatIs_ReachThePipeline",
        "ADynamicOffset_ChoosesWhatTheShaderReads",
        "AComputeShader_WritesABuffer",
        "ABundle_DrawsWhatWasRecordedIntoIt",
        "Texels_WrittenFromMemory_ComeBack",
        "WhatAnObjectIs_IsReadBackFromThePage",
        "AWrongCall_IsToldByAnErrorScope",
        "AnErrorOutsideAScope_IsRaisedByTheDevice",
        "AWrongShader_IsToldWithItsLine",
        "ACallThatFailsWhileWritten_LeavesNothingBehind",
        "ADisposedObject_IsRefused_AndItsNumberServesAnother",
        "MemoryOnTheGpu_IsFreedByDisposing",
        "CallsAndTheirLists_LeaveNoGarbage",
        "ACanvas_IsDrawnInto",
        "ADestroyedDevice_SaysItIsLost"
    ];

    private Dictionary<string, string> _reports;

    [OneTimeSetUp]
    public async Task RunThePage()
    {
        var program = PageBrowser.Find();
        if (program == null)
        {
            Skip("This machine has neither Edge nor Chrome.");
            return;
        }

        using var server = new PageServer(Path.Combine(TestContext.CurrentContext.TestDirectory, "page", "wwwroot"));
        using (PageBrowser.Open(program, server.Address))
        {
            await server.Ended.WaitAsync(TimeSpan.FromMinutes(2));
        }

        _reports = new Dictionary<string, string>(server.Reports);
        if (_reports.TryGetValue("NoAdapter", out var reason)) Skip(reason);
        if (_reports.TryGetValue("Page", out var failure)) Assert.Fail(failure);
    }

    [TestCaseSource(nameof(Names))]
    public void Check(string name)
    {
        Assert.That(_reports, Does.ContainKey(name), "the page did not run it");
        Assert.That(_reports[name], Is.Empty);
    }

    [Test]
    public void EveryCheckOfThePage_IsNamedHere()
    {
        Assert.That(_reports.Keys.Where(name => name != "End"), Is.EquivalentTo(Names));
    }

    private static void Skip(string reason)
    {
        if (Environment.GetEnvironmentVariable(NeedABrowser) == "1") Assert.Fail(reason);
        Assert.Ignore(reason);
    }
}
