using System;
using System.Threading;
using NUnit.Framework;

namespace Adamantium.Metal.Tests;

/// <summary>Commands a test gives the device and waits for.</summary>
internal static class DeviceWork
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    public static void CommitAndWait(CommandQueue queue, CommandBuffer commands)
    {
        using var done = new ManualResetEventSlim();
        var failure = string.Empty;
        using var options = new CommitOptions();
        options.AddFeedbackHandler(feedback =>
        {
            failure = feedback.Error == null ? string.Empty : feedback.Error.Description;
            done.Set();
        });
        queue.Commit([commands], 1, options);

        Assert.That(done.Wait(Patience), Is.True, "the device is done in time");
        Assert.That(failure, Is.Empty, "what the device says of the commands");
    }
}
