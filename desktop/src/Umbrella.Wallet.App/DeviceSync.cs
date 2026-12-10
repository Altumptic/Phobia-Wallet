using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Umbrella.Wallet.Infrastructure;

namespace Umbrella.Wallet.App;

/// <summary>What one device knows that the recovery phrase does not bring to another.</summary>
public sealed record SyncBundle(
    DateTimeOffset MadeAt,
    List<AddressBookEntry> Contacts,
    Dictionary<string, string> Notes,
    string Servers,
    string Theme,
    string Accent,
    string Language,
    string Currency);

/// <summary>
/// Moving contacts, notes and preferences between a computer and a phone, as one file and with no server
/// or account.
///
/// The file is sealed (AES-256-GCM, HKDF) under a key derived from the wallet's own secret, so it opens
/// only in the same wallet: it can travel by cable, messenger or cloud drive, and whoever carries it
/// learns nothing but its size. No keys and no recovery phrase are in it — each device already has those.
/// </summary>
public static class DeviceSync
{
    private const string Domain = "phobia-device-sync-v1";

    /// <summary>The secret a sync file is sealed to. A hidden wallet (BIP39 passphrase) is its own wallet,
    /// so its file does not open in the ordinary one.</summary>
    private static string Secret(string mnemonic, string passphrase) =>
        passphrase.Length == 0 ? mnemonic : mnemonic + "\n" + passphrase;

    public static byte[] Seal(SyncBundle bundle, string mnemonic, string passphrase = "")
    {
        var plain = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(bundle));
        try
        {
            return SealedFile.Seal(plain, Secret(mnemonic, passphrase), Domain);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    /// <summary>The bundle in a file, or null when it is not a sync file of this wallet.</summary>
    public static SyncBundle? Open(byte[] file, string mnemonic, string passphrase = "")
    {
        var plain = SealedFile.Open(file, Secret(mnemonic, passphrase), Domain, out var legacy);
        if (plain is null || legacy) return null;
        try
        {
            var bundle = JsonSerializer.Deserialize<SyncBundle>(Encoding.UTF8.GetString(plain));
            return bundle is { Contacts: not null, Notes: not null } ? bundle : null;
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    /// <summary>Adds the contacts this device does not have. What is already here is never overwritten.</summary>
    public static int Merge(List<AddressBookEntry> mine, IEnumerable<AddressBookEntry> theirs)
    {
        var added = 0;
        foreach (var entry in theirs)
        {
            if (string.IsNullOrWhiteSpace(entry.Address) ||
                mine.Any(e => e.Address.Equals(entry.Address, StringComparison.OrdinalIgnoreCase)
                              && e.Chain.Equals(entry.Chain, StringComparison.OrdinalIgnoreCase)))
                continue;
            mine.Add(entry);
            added++;
        }

        return added;
    }

    /// <summary>The same for notes: a note already written here stays as it is.</summary>
    public static int Merge(Dictionary<string, string> mine, IReadOnlyDictionary<string, string> theirs)
    {
        var added = 0;
        foreach (var (transaction, note) in theirs)
        {
            if (string.IsNullOrWhiteSpace(note) || mine.ContainsKey(transaction)) continue;
            mine[transaction] = note;
            added++;
        }

        return added;
    }
}
