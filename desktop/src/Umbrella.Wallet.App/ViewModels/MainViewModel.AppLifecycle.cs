using System;

namespace Umbrella.Wallet.App.ViewModels;

/// <summary>
/// Locking when the app is left. On a phone the wallet is not "minimised" or closed: it goes to the
/// background, and Android may keep it there for days. Auto-lock lived only in the desktop window, so
/// the phone never locked — neither after the idle time nor when put away, whatever Settings said.
/// </summary>
public partial class MainViewModel
{
    private DateTimeOffset? _leftAt;

    /// <summary>The app went to the background (or the screen turned off).</summary>
    public void OnAppBackgrounded(DateTimeOffset? now = null)
    {
        _leftAt = now ?? DateTimeOffset.UtcNow;
        if (IsUnlocked && LockOnMinimize) LockVault();
    }

    /// <summary>The app is in front again: locked if it was away for the auto-lock time or longer. A
    /// timer cannot be trusted for this — the system pauses a background app's timers.</summary>
    public void OnAppForegrounded(DateTimeOffset? now = null)
    {
        var left = _leftAt;
        _leftAt = null;
        if (left is null || !IsUnlocked || AutoLockMinutes <= 0) return;
        var away = (now ?? DateTimeOffset.UtcNow) - left.Value;
        // A clock set backwards while the app was away counts as away too long, not as no time at all.
        if (away < TimeSpan.Zero || away >= TimeSpan.FromMinutes(AutoLockMinutes)) LockVault();
    }
}
