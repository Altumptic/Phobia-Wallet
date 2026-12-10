using Umbrella.Wallet.App;
using Umbrella.Wallet.Core.Safety;
using Umbrella.Wallet.Infrastructure.Network;
using Avalonia.Media;

namespace Umbrella.Wallet.Core.Tests;

/// <summary>
/// A set of servers pasted as one line is all-or-nothing and gets exactly the checks a single typed
/// server gets: a set is the easiest way to point somebody's wallet at a stranger's machines.
/// </summary>
[Collection(SharedAppStateCollection.Name)]
public sealed class ServerSetTests : IDisposable
{
    private readonly string _before = ChainEndpoints.Serialise();

    public void Dispose() => ChainEndpoints.Restore(_before);

    [Fact]
    public void A_good_set_replaces_the_choices_and_reads_back_the_same()
    {
        ChainEndpoints.Restore("LTC=https://old.example/api");

        Assert.True(ChainEndpoints.TryApplySet("BTC=https://node.example/api/\n ETH=https://rpc.example", out var applied, out var refused));

        Assert.Equal(2, applied);
        Assert.Empty(refused);
        Assert.Equal("https://node.example/api", ChainEndpoints.OverrideFor("BTC"));
        Assert.Null(ChainEndpoints.OverrideFor("LTC"));   // the set replaces, it does not add
        Assert.True(ChainEndpoints.TryApplySet(ChainEndpoints.Serialise(), out applied, out _));
        Assert.Equal(2, applied);
    }

    [Theory]
    [InlineData("BTC=https://good.example/api;ETH=http://plain.example")]        // unencrypted
    [InlineData("BTC=https://good.example/api;ETH=https://user:pw@rpc.example")] // credentials
    [InlineData("BTC=https://good.example/api;NOPE=https://x.example")]          // no such chain
    [InlineData("BTC=https://good.example/api;just some words")]
    [InlineData("")]
    public void One_bad_entry_means_nothing_changes(string set)
    {
        ChainEndpoints.Restore("LTC=https://kept.example/api");

        Assert.False(ChainEndpoints.TryApplySet(set, out var applied, out _));

        Assert.Equal(0, applied);
        Assert.Equal("https://kept.example/api", ChainEndpoints.OverrideFor("LTC"));
        Assert.Null(ChainEndpoints.OverrideFor("BTC"));
    }

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":1,"result":"0x10d4f2a"}""", 17649450L)]
    [InlineData("""{"error":{"code":-32000}}""", null)]
    [InlineData("<html>not a node</html>", null)]
    public void An_ethereum_node_is_recognised_by_its_block_number(string body, long? height) =>
        Assert.Equal(height, EndpointProbe.EthHeight(body));

    [Fact]
    public void Every_accent_reads_on_every_theme()
    {
        static double L(Color c)
        {
            static double Ch(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }
        static double Contrast(Color a, Color b) => (Math.Max(L(a), L(b)) + 0.05) / (Math.Min(L(a), L(b)) + 0.05);

        foreach (var accent in Theming.AccentIds)
        foreach (var theme in Theming.Themes)
        {
            var colour = Color.Parse(Theming.AccentColours(accent, Theming.IsLightTheme(theme.Id))[1]);
            var palette = Theming.PaletteOf(theme.Id)!;
            foreach (var surface in new[] { "UmBg", "UmCard" })
            {
                var ratio = Contrast(colour, Color.Parse(palette[surface]));
                Assert.True(ratio >= 4.5, $"{accent} on {theme.Id} {surface}: {ratio:0.0}:1");
            }
            Assert.True(Contrast(Theming.AccentTextFor(colour), colour) >= 4.5, $"label on {accent} ({theme.Id})");
        }
    }
}

/// <summary>A node's refusal reaches the user as a reason, not as "Malformed quote".</summary>
public sealed class ThorchainRefusalTests
{
    [Fact]
    public void A_halted_pair_says_trading_is_paused()
    {
        var (quote, error) = ThorchainSwapClient.ParseQuote(
            """{"code":3,"message":"failed to simulate swap: failed to simulate handler: trading is halted, can't process swap: invalid request","details":[]}""",
            "BTC", "ETH", 0.01m);

        Assert.Null(quote);
        Assert.StartsWith("THORChain: the network has paused trading", error, StringComparison.Ordinal);
        Assert.Contains("trading is halted", error, StringComparison.Ordinal);
        Assert.DoesNotContain("Malformed", error, StringComparison.Ordinal);
    }
}

/// <summary>The NEAR history server's newer answer: the amount only on the transaction as a whole.</summary>
public sealed class NearSummedDepositTests
{
    [Fact]
    public void The_amount_is_read_from_the_sum_when_the_action_has_none()
    {
        var rows = AccountHistoryClient.ParseNear("""
            {"txns":[{"signer_account_id":"me.near","receiver_account_id":"you.near","transaction_hash":"abc",
              "block_timestamp":"1729427376265013918","outcomes":{"status":true},
              "actions":[{"action":"TRANSFER","deposit":null}],"actions_agg":{"deposit":2.5e24}}]}
            """, "me.near");

        var row = Assert.Single(rows);
        Assert.Equal("Sent", row.Kind);
        Assert.Equal("2.5", row.Amount);
    }
}

/// <summary>The balance card is the one coloured surface: its white figures must read at both ends of it.</summary>
public sealed class BalanceCardContrastTests
{
    [Fact]
    public void White_reads_on_the_balance_card_in_every_accent()
    {
        static double L(Color c)
        {
            static double Ch(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * Ch(c.R) + 0.7152 * Ch(c.G) + 0.0722 * Ch(c.B);
        }

        foreach (var accent in Theming.AccentIds)
        foreach (var light in new[] { true, false })
        {
            var (from, to) = Theming.HeroColours(accent, light);
            foreach (var end in new[] { from, to })
            {
                var ratio = 1.05 / (L(Color.Parse(end)) + 0.05);
                Assert.True(ratio >= 4.5, $"white on {accent} ({(light ? "light" : "dark")}) {end}: {ratio:0.0}:1");
            }
        }
    }
}
