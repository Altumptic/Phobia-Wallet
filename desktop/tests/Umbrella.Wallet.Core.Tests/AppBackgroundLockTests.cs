using Umbrella.Wallet.App.ViewModels;
using Umbrella.Wallet.Infrastructure;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// A phone wallet that is put away must not stay open. Auto-lock existed only in the desktop window: on
/// Android the wallet never locked, neither after the idle time nor in the background.
/// </summary>
[Collection(SharedAppStateCollection.Name)]
public sealed class AppBackgroundLockTests : IDisposable
{
    private const string Password = "umbrella-background-lock-2026";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"umbrella-bglock-{Guid.NewGuid():N}");
    private static readonly DateTimeOffset Left = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    public void Dispose()
    {
        TestDataIsolation.RestoreBaselineSettings();
        try { if (Directory.Exists(_dir)) Directory.Delete(_dir, recursive: true); }
        catch { /* best effort */ }
    }

    private async Task<MainViewModel> OpenWalletAsync(int autoLockMinutes, bool lockOnLeave = false)
    {
        TestDataIsolation.RestoreBaselineSettings();
        var vm = new MainViewModel(new EncryptedFileSeedVault(Path.Combine(_dir, "vault.json")));
        vm.Password = Password;
        vm.ConfirmPassword = Password;
        await vm.CreateWalletCommand.ExecuteAsync(null);
        vm.ConfirmPhraseBackupCommand.Execute(null);
        await BackgroundRefresh.SettleAsync(vm);
        vm.AutoLockChoice = autoLockMinutes == 0 ? "Off" : "5 minutes";
        Assert.Equal(autoLockMinutes, vm.AutoLockMinutes);
        vm.LockOnMinimize = lockOnLeave;
        Assert.True(vm.IsUnlocked);
        return vm;
    }

    [Fact]
    public async Task Coming_back_after_the_auto_lock_time_finds_it_locked()
    {
        var vm = await OpenWalletAsync(autoLockMinutes: 5);

        vm.OnAppBackgrounded(Left);
        vm.OnAppForegrounded(Left.AddMinutes(4));
        Assert.True(vm.IsUnlocked);          // a short trip to another app

        vm.OnAppBackgrounded(Left);
        vm.OnAppForegrounded(Left.AddMinutes(5));
        Assert.False(vm.IsUnlocked);
    }

    [Fact]
    public async Task A_clock_set_back_while_away_locks_it()
    {
        var vm = await OpenWalletAsync(autoLockMinutes: 5);

        vm.OnAppBackgrounded(Left);
        vm.OnAppForegrounded(Left.AddHours(-1));

        Assert.False(vm.IsUnlocked);
    }

    [Fact]
    public async Task Lock_when_put_away_locks_at_once()
    {
        var vm = await OpenWalletAsync(autoLockMinutes: 5, lockOnLeave: true);

        vm.OnAppBackgrounded(Left);

        Assert.False(vm.IsUnlocked);
    }

    [Fact]
    public async Task With_auto_lock_off_it_stays_open()
    {
        var vm = await OpenWalletAsync(autoLockMinutes: 0);

        vm.OnAppBackgrounded(Left);
        vm.OnAppForegrounded(Left.AddDays(2));

        Assert.True(vm.IsUnlocked);
    }
}
