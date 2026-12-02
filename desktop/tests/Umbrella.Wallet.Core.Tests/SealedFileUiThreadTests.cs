using Umbrella.Wallet.Infrastructure;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// Reading a sealed record on the UI thread must never wait for the UI thread.
///
/// <see cref="SealedFile.Read"/> blocked on its async twin. Awaited on the UI thread, the file read
/// resumes on the UI thread, which was the one blocked: unlocking froze for good whenever the read did
/// not complete at once. Found with the headless harness: after a first refresh the activity file was
/// large enough, and the window never opened (0% CPU, no end). This runs the read on a thread whose
/// synchronisation context, like a busy UI thread, never runs what is posted to it.
/// </summary>
public sealed class SealedFileUiThreadTests : IDisposable
{
    private const string Secret = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
    private readonly string _path = Path.Combine(Path.GetTempPath(), $"umbrella-sealed-ui-{Guid.NewGuid():N}.bin");

    public void Dispose()
    {
        try { File.Delete(_path); } catch { /* best effort */ }
    }

    /// <summary>Takes posts and never runs them: a UI thread that is blocked.</summary>
    private sealed class BlockedUiContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) { /* never runs while blocked */ }
        public override void Send(SendOrPostCallback d, object? state) => d(state);
    }

    [Fact]
    public void A_large_record_is_read_on_a_blocked_ui_thread_without_freezing()
    {
        // Several megabytes, so the file read does not complete synchronously.
        var plain = new byte[8 * 1024 * 1024];
        Random.Shared.NextBytes(plain);
        SealedFile.Write(_path, plain, Secret, "test-ui-v1");

        byte[]? read = null;
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new BlockedUiContext());
            read = SealedFile.Read(_path, Secret, "test-ui-v1");
        }) { IsBackground = true };
        thread.Start();

        Assert.True(thread.Join(TimeSpan.FromSeconds(20)), "SealedFile.Read waited for the thread it was blocking");
        Assert.Equal(plain, read);
    }
}
