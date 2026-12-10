using Umbrella.Wallet.Infrastructure;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// The vault files in <c>core/fixtures</c> are read by this code and by the Rust reader (<c>core/phobia-vault</c>).
/// Both sides pinned to the same bytes: a change to the format on either side fails a test.
/// The phrases and passwords are public test values.
/// </summary>
public sealed class VaultFixtureTests
{
    private const string Phrase = "abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon abandon about";
    private const string Decoy = "legal winner thank year wave sausage worth useful legal winner thank yellow";

    private static string Fixture(string name)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "VERSION"))) dir = dir.Parent;
        Assert.NotNull(dir);
        return Path.Combine(dir!.FullName, "core", "fixtures", name);
    }

    [Theory]
    [InlineData("vault-one.bin", "public-fixture-password-1", Phrase)]
    [InlineData("vault-duress.bin", "public-fixture-password-1", Phrase)]
    [InlineData("vault-duress.bin", "public-fixture-password-2", Decoy)]
    [InlineData("vault-unicode.bin", "пароль-fixture-123-2026", Phrase)]
    public async Task The_shared_fixture_opens_to_its_phrase(string file, string password, string phrase) =>
        Assert.Equal(phrase, await new EncryptedFileSeedVault(Fixture(file)).UnlockAsync(password));
}
