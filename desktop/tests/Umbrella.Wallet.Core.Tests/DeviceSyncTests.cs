using Umbrella.Wallet.App;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// The sync file travels through messengers and cloud drives, so it must open only in the wallet that made
/// it; and opening it must add to what is on the device, never overwrite it.
/// </summary>
public sealed class DeviceSyncTests
{
    private const string Phrase = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
    private const string Other = "legal winner thank year wave sausage worth useful legal winner thank yellow";

    private static SyncBundle Bundle() => new(
        new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero),
        [new AddressBookEntry("landlord", "bc1qexample", "BTC")],
        new Dictionary<string, string> { ["tx1"] = "rent" },
        "BTC=https://node.example/api", "altumptic-dark", "teal", "uk", "EUR");

    [Fact]
    public void The_same_wallet_reads_it_back()
    {
        var opened = DeviceSync.Open(DeviceSync.Seal(Bundle(), Phrase), Phrase);

        Assert.NotNull(opened);
        Assert.Equal("landlord", Assert.Single(opened.Contacts).Label);
        Assert.Equal("rent", opened.Notes["tx1"]);
        Assert.Equal("teal", opened.Accent);
    }

    [Fact]
    public void Nobody_else_can_and_nothing_is_readable_in_it()
    {
        var file = DeviceSync.Seal(Bundle(), Phrase);

        Assert.Null(DeviceSync.Open(file, Other));
        Assert.Null(DeviceSync.Open(file, Phrase, "a hidden wallet"));
        var text = System.Text.Encoding.UTF8.GetString(file);
        Assert.DoesNotContain("landlord", text, StringComparison.Ordinal);
        Assert.DoesNotContain("node.example", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_changed_byte_or_some_other_file_opens_as_nothing()
    {
        var file = DeviceSync.Seal(Bundle(), Phrase);
        file[^1] ^= 1;

        Assert.Null(DeviceSync.Open(file, Phrase));
        Assert.Null(DeviceSync.Open([1, 2, 3], Phrase));
    }

    [Fact]
    public void Merging_adds_what_is_missing_and_keeps_what_is_here()
    {
        var contacts = new List<AddressBookEntry> { new("Landlord (mine)", "BC1QEXAMPLE", "BTC") };
        var notes = new Dictionary<string, string> { ["tx1"] = "my own words" };

        Assert.Equal(1, DeviceSync.Merge(contacts, [.. Bundle().Contacts, new AddressBookEntry("mum", "0xabc", "ETH")]));
        Assert.Equal(1, DeviceSync.Merge(notes, new Dictionary<string, string> { ["tx1"] = "rent", ["tx2"] = "gift" }));

        Assert.Equal("Landlord (mine)", contacts[0].Label);
        Assert.Equal("my own words", notes["tx1"]);
        Assert.Equal("gift", notes["tx2"]);
    }
}

/// <summary>The two buttons, in the wallet itself.</summary>
[Collection(SharedAppStateCollection.Name)]
public sealed class DeviceSyncScreenTests : IDisposable
{
    private const string Password = "umbrella-device-sync-2026";
    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"umbrella-sync-{Guid.NewGuid():N}");

    public void Dispose()
    {
        TestDataIsolation.RestoreBaselineSettings();
        try { Directory.Delete(_dir, recursive: true); }
        catch { /* best effort */ }
    }

    [Fact]
    public async Task Saved_here_opened_here_and_a_strangers_file_is_refused()
    {
        TestDataIsolation.RestoreBaselineSettings();
        Directory.CreateDirectory(_dir);
        var vm = new App.ViewModels.MainViewModel(new Umbrella.Wallet.Infrastructure.EncryptedFileSeedVault(Path.Combine(_dir, "vault.json")));
        vm.Password = Password;
        vm.ConfirmPassword = Password;
        await vm.CreateWalletCommand.ExecuteAsync(null);
        vm.ConfirmPhraseBackupCommand.Execute(null);
        await BackgroundRefresh.SettleAsync(vm);
        var file = Path.Combine(_dir, "phobia.phobiasync");
        vm.PickFileAsync = (_, _, _) => Task.FromResult<string?>(file);

        await vm.ExportSyncCommand.ExecuteAsync(null);
        Assert.True(File.Exists(file), vm.SyncMessage);
        await vm.ImportSyncCommand.ExecuteAsync(null);
        Assert.Equal(string.Format(Loc.Instance["sync.done"], 0, 0), vm.SyncMessage);

        await File.WriteAllBytesAsync(file, DeviceSync.Seal(
            new SyncBundle(DateTimeOffset.UtcNow, [], [], "", "", "", "", ""), "somebody else's words"));
        await vm.ImportSyncCommand.ExecuteAsync(null);
        Assert.Equal(Loc.Instance["sync.notMine"], vm.SyncMessage);
    }
}
