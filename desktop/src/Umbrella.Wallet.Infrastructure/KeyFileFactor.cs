using System.Security.Cryptography;
using System.Text;

namespace Umbrella.Wallet.Infrastructure;

/// <summary>
/// The optional second factor: a small file the user keeps somewhere else, such as a USB stick.
///
/// Its 32 random bytes go into the vault's key derivation as Argon2id's secret value, so a vault written
/// with it cannot be opened by the password alone, offline or otherwise. A code from a phone app could not
/// do that: with no server to check it, it would only be a screen in front of a file that opens without it.
///
/// Losing the file does not lose the money: the 24 words restore the wallet without it.
///
/// What is loaded here lives for one unlocked session and is cleared when the wallet locks.
/// </summary>
public static class KeyFileFactor
{
    private const string Header = "PHOBIA-KEY-FILE-1";
    private const int SecretSize = 32;
    private static readonly object Gate = new();
    private static byte[]? _current;

    public static bool IsLoaded
    {
        get { lock (Gate) return _current is not null; }
    }

    /// <summary>A copy of the loaded secret, or null. The caller clears it.</summary>
    public static byte[]? Current()
    {
        lock (Gate) return _current is null ? null : (byte[])_current.Clone();
    }

    public static void Use(byte[]? secret)
    {
        lock (Gate)
        {
            if (_current is not null) CryptographicOperations.ZeroMemory(_current);
            _current = secret is null ? null : (byte[])secret.Clone();
        }
    }

    /// <summary>The contents of a new key file.</summary>
    public static byte[] NewFile() =>
        Encoding.ASCII.GetBytes($"{Header}\n{Convert.ToBase64String(RandomNumberGenerator.GetBytes(SecretSize))}\n");

    /// <summary>The secret in a key file, or null when the bytes are not one.</summary>
    public static byte[]? Parse(byte[] contents)
    {
        if (contents is null || contents.Length > 256) return null;
        var lines = Encoding.ASCII.GetString(contents).Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length != 2 || lines[0] != Header) return null;

        var secret = new byte[SecretSize + 3];
        if (!Convert.TryFromBase64String(lines[1], secret, out var written) || written != SecretSize) return null;
        return secret[..SecretSize];
    }

    /// <summary>The secret in the file at a path, or null when it is missing, unreadable or not a key file.</summary>
    public static byte[]? ReadFrom(string? path)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path) || new FileInfo(path).Length > 256) return null;
            return Parse(File.ReadAllBytes(path));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
