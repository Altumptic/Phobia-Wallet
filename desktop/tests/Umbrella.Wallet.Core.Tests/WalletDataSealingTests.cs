using System.Text.Json;
using Umbrella.Wallet.App;
using Umbrella.Wallet.Infrastructure;
using Umbrella.Wallet.Infrastructure.Network;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// Each wallet's own records on the device — history, activity, swaps, balances, watched addresses,
/// what a scan found — are sealed with a key from that wallet's secret (PSB exception E-1, closed).
///
/// They were plain text, keyed by the wallet entry alone, and one entry can open to several wallets: the
/// duress password opens a decoy in the vault's other slot, a passphrase a hidden wallet behind the same
/// phrase. All of them read the same files, so the decoy listed the real wallet's history and sends
/// (PHB-2026-11). Keyed by the secret, each has its own.
/// </summary>
public sealed class WalletDataSealingTests : IDisposable
{
    private const string Phrase = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
    private const string DecoyPhrase = "legal winner thank year wave sausage worth useful legal winner thank yellow";

    private readonly string _dir = Path.Combine(Path.GetTempPath(), $"umbrella-sealing-{Guid.NewGuid():N}");

    public WalletDataSealingTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    // ---- the key -------------------------------------------------------------------------------------

    [Fact]
    public void The_tag_follows_the_secret_and_the_passphrase()
    {
        var real = WalletDataKey.For("main", Phrase);

        Assert.Equal(real.Tag, WalletDataKey.For("main", Phrase).Tag);           // same wallet, same files
        Assert.NotEqual(real.Tag, WalletDataKey.For("main", DecoyPhrase).Tag);   // the decoy: its own
        Assert.NotEqual(real.Tag, WalletDataKey.For("main", Phrase, "x").Tag);   // a hidden wallet: its own
        Assert.Matches("^[0-9a-f]{16}$", real.Tag);
        Assert.Equal($"main-{real.Tag}.bin", real.FileName);
    }

    [Fact]
    public void The_key_never_prints_its_secret()
    {
        var key = WalletDataKey.For("main", Phrase, "hidden passphrase");

        Assert.DoesNotContain("abandon", key.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain("hidden", key.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_record_sealed_by_one_key_does_not_open_with_another()
    {
        var path = Path.Combine(_dir, "r.bin");
        WalletDataKey.For("main", Phrase).Write(path, new List<string> { "secret" }, "test-v1");

        Assert.Null(WalletDataKey.For("main", DecoyPhrase).Read<List<string>>(path, "test-v1"));
        Assert.Null(WalletDataKey.For("main", Phrase).Read<List<string>>(path, "another-store-v1"));
        Assert.Equal("secret", Assert.Single(WalletDataKey.For("main", Phrase).Read<List<string>>(path, "test-v1")!));
    }

    // ---- plain files from Beta 6 and older --------------------------------------------------------------
    //
    // They were taken over by whichever secret opened the entry first after updating. The decoy opened
    // first then sealed the real wallet's history under ITS key and listed it (Bugbot, High, #169).
    // Nothing can tell the decoy apart (the vault is built so), so the files are deleted unread.

    private static readonly string[] PlainFiles = ["activity.json", "swaps.json", "balances.json", "watch-addresses.json"];

    private void WritePlainRecords()
    {
        File.WriteAllText(Path.Combine(_dir, "activity.json"), JsonSerializer.Serialize(new List<ActivityStore.Entry>
        {
            new("Sent", "BTC", "0.1", "bc1qfriend", "now", "https://x/tx/1", WalletId: "main"),
        }));
        File.WriteAllText(Path.Combine(_dir, "swaps.json"), JsonSerializer.Serialize(new List<SwapStore.Entry>
        {
            new("main", "NearIntents", "SOL", "ETH", 1m, 0.04m, "dep-1", null, null, "tx1", 1),
        }));
        File.WriteAllText(Path.Combine(_dir, "balances.json"), """{"Wallets":{"main":[{"Symbol":"BTC","Address":"bc1qcold","Amount":2.5,"Price":1,"Change":0}]}}""");
        File.WriteAllText(Path.Combine(_dir, "watch-addresses.json"), JsonSerializer.Serialize(new List<WatchAddress> { new("BTC", "bc1qcoldstorage", "cold") }));
        Directory.CreateDirectory(Path.Combine(_dir, "history"));
        File.WriteAllText(Path.Combine(_dir, "history", "main.json"), "[]");
        Directory.CreateDirectory(Path.Combine(_dir, "found"));
        File.WriteAllText(Path.Combine(_dir, "found", "main.json"), "{}");
    }

    [Fact]
    public async Task A_decoy_opened_first_after_updating_is_given_none_of_the_plain_records()
    {
        WritePlainRecords();
        var decoy = WalletDataKey.For("main", DecoyPhrase);

        Assert.Empty(new ActivityStore(Path.Combine(_dir, "activity"), Path.Combine(_dir, "activity.json")).Load(decoy));
        Assert.Empty(new SwapStore(Path.Combine(_dir, "swaps"), Path.Combine(_dir, "swaps.json")).Load(decoy));
        Assert.Empty(new BalanceStore(Path.Combine(_dir, "balances"), Path.Combine(_dir, "balances.json")).Load(decoy));
        Assert.Empty(await new WatchAddressStore(Path.Combine(_dir, "watched"), Path.Combine(_dir, "watch-addresses.json")).LoadAsync(decoy));
        Assert.Empty(new HistoryStore(Path.Combine(_dir, "history")).Load(decoy));

        // Read by nobody, and gone: the real wallet opened next is not handed them either.
        foreach (var name in PlainFiles) Assert.False(File.Exists(Path.Combine(_dir, name)), name);
        Assert.False(File.Exists(Path.Combine(_dir, "history", "main.json")));
        var real = WalletDataKey.For("main", Phrase);
        Assert.Empty(new ActivityStore(Path.Combine(_dir, "activity"), Path.Combine(_dir, "activity.json")).Load(real));
        Assert.Empty(await new WatchAddressStore(Path.Combine(_dir, "watched"), Path.Combine(_dir, "watch-addresses.json")).LoadAsync(real));
    }

    [Fact]
    public void Startup_deletes_every_plain_record_and_leaves_the_sealed_ones()
    {
        WritePlainRecords();
        var key = WalletDataKey.For("main", Phrase);
        var sealedHistory = Path.Combine(_dir, "history", key.FileName);
        key.Write(sealedHistory, new List<string> { "x" }, "phobia-history-v1");

        var removed = LegacyRecords.Discard(_dir);

        Assert.Equal(6, removed.Count);
        foreach (var name in PlainFiles) Assert.False(File.Exists(Path.Combine(_dir, name)), name);
        Assert.False(File.Exists(Path.Combine(_dir, "found", "main.json")));
        Assert.True(File.Exists(sealedHistory));
        Assert.Empty(LegacyRecords.Discard(_dir));   // nothing left the second time
    }

    [Fact]
    public void The_decoy_is_not_shown_the_real_wallets_sends()
    {
        var store = new ActivityStore(Path.Combine(_dir, "activity"), Path.Combine(_dir, "activity.json"));
        store.Save(WalletDataKey.For("main", Phrase),
            [new ActivityStore.Entry("Sent", "BTC", "1.5", "bc1qcold", "now", "https://x/tx/9", WalletId: "main")]);

        Assert.Empty(store.Load(WalletDataKey.For("main", DecoyPhrase)));
        Assert.Single(store.Load(WalletDataKey.For("main", Phrase)));
    }

    [Fact]
    public async Task Each_wallet_behind_one_entry_keeps_its_own_watch_list()
    {
        var store = new WatchAddressStore(Path.Combine(_dir, "watched"), Path.Combine(_dir, "watch-addresses.json"));
        var real = WalletDataKey.For("main", Phrase);
        var decoy = WalletDataKey.For("main", DecoyPhrase);

        await store.SaveAsync(real, [new WatchAddress("BTC", "bc1qcoldstorage", "cold")]);
        Assert.Empty(await store.LoadAsync(decoy));
        await store.SaveAsync(decoy, [new WatchAddress("ETH", "0xdecoy", "")]);
        Assert.Equal("bc1qcoldstorage", Assert.Single(await store.LoadAsync(real)).Address);
        Assert.DoesNotContain("bc1qcoldstorage", string.Concat(Directory.GetFiles(Path.Combine(_dir, "watched")).Select(File.ReadAllText)), StringComparison.Ordinal);
    }

    // ---- delete everything ---------------------------------------------------------------------------

    [Fact]
    public void Delete_everything_removes_the_sealed_records_and_any_plain_file_left_from_before()
    {
        var key = WalletDataKey.For("main", Phrase);
        foreach (var store in new[] { "history", "activity", "swaps", "balances", "watched", "found" })
        {
            Directory.CreateDirectory(Path.Combine(_dir, store));
            key.Write(Path.Combine(_dir, store, key.FileName), new List<string> { "x" }, store);
        }
        foreach (var legacy in new[] { "activity.json", "swaps.json", "balances.json", "watch-addresses.json" })
            File.WriteAllText(Path.Combine(_dir, legacy), "[]");

        var result = DataWiper.WipeAll(_dir);

        Assert.Empty(result.Failed);
        Assert.Empty(Directory.EnumerateFileSystemEntries(_dir));
    }
}
