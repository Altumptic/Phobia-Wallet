using System;
using System.Collections.Generic;
using System.IO;

namespace Umbrella.Wallet.Infrastructure;

/// <summary>
/// The plain-text records versions up to Beta 6 kept: the activity log, the swaps, the cached balances,
/// the watched addresses, each wallet's history and what a scan of other paths found.
///
/// They are deleted, not taken over. They were kept per wallet ENTRY, and one entry opens to more than
/// one wallet: the duress password opens the decoy, a passphrase opens a hidden wallet. Nothing on this
/// device can tell which of those wrote a plain file (the vault is built so that nobody can tell whether a
/// decoy exists at all), so handing the file to whichever wallet opened first after the update gave the
/// real wallet's history to the decoy whenever the decoy was opened first (PHB-2026-11, review on #169).
/// Deleting loses nothing that cannot be had again except the local activity log and unfinished swaps:
/// history and balances are read from the chains again, a scan can be run again, watched addresses are
/// added again. The release notes say so.
/// </summary>
public static class LegacyRecords
{
    /// <summary>Deletes every plain-text record file under <paramref name="dataRoot"/> (the data folder by default).</summary>
    /// <returns>The files that were removed, for the activity entry and the tests.</returns>
    public static IReadOnlyList<string> Discard(string? dataRoot = null)
    {
        var root = dataRoot ?? AppPaths.DataRoot;
        var removed = new List<string>();

        foreach (var name in new[] { "activity.json", "swaps.json", "balances.json", "watch-addresses.json" })
            TryDelete(Path.Combine(root, name), removed);

        // history/<wallet>.json and found/<wallet>.json; the sealed files beside them end in .bin.
        foreach (var folder in new[] { "history", "found" })
        {
            var dir = Path.Combine(root, folder);
            if (!Directory.Exists(dir)) continue;
            foreach (var file in Directory.EnumerateFiles(dir, "*.json"))
                TryDelete(file, removed);
        }

        return removed;
    }

    /// <summary>Deletes one plain file if it is there; used by each store too, so a file an old backup put
    /// back is never read either.</summary>
    public static void DiscardFile(string path) => TryDelete(path, null);

    private static void TryDelete(string path, List<string>? removed)
    {
        try
        {
            if (!File.Exists(path)) return;
            File.Delete(path);
            removed?.Add(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Left for the next start; no store reads it in the meantime.
        }
    }
}
