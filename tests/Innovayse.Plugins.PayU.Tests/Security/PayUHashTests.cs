using Innovayse.Plugins.PayU.Security;

namespace Innovayse.Plugins.PayU.Tests.Security;

/// <summary>The SHA-512 formulas, against digests computed outside the plugin.</summary>
public sealed class PayUHashTests
{
    [Fact]
    public void PaymentRequest_MatchesTheDocumentedFormula()
    {
        // printf '%s' 'testKey1|INV-1036|2.00|Invoice INV-1036|Guest|payer@example.com|||||||||||testSalt1' | sha512sum
        const string expected =
            "532a8befb69cab612c3eb6f4e07691b0665246961658c6095527f6dda452ac92e2ed34c23bcb8f1b5d50ebc892f6fff6d9589257937b9623772db3de90e2ab17";

        var hash = PayUHash.ForPaymentRequest("testKey1", "INV-1036", "2.00", "Invoice INV-1036", "Guest", "payer@example.com", "testSalt1");

        Assert.Equal(expected, hash);
    }

    [Fact]
    public void Command_MatchesTheDocumentedFormula()
    {
        // printf '%s' 'testKey1|verify_payment|INV-1036|testSalt1' | sha512sum
        const string expected =
            "0f1521a56aecc9488723e0d8b1cd0c24125699f46df2aa0f6fe7934d8b1679abf1ba2eaced87e660eedb2293cffd68b6e18cca0985850b174d74d8a9f254b8d2";

        Assert.Equal(expected, PayUHash.ForCommand("testKey1", "verify_payment", "INV-1036", "testSalt1"));
    }

    [Fact]
    public void Matches_AcceptsUpperCaseHex()
    {
        var hash = PayUHash.ForCommand("k", "c", "v", "s");

        Assert.True(PayUHash.Matches(hash, hash.ToUpperInvariant()));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("abc")]
    public void Matches_RefusesMissingOrShortHashes(string? received)
    {
        Assert.False(PayUHash.Matches(PayUHash.ForCommand("k", "c", "v", "s"), received));
    }

    [Fact]
    public void Matches_RefusesNonHexOfTheRightLength()
    {
        var hash = PayUHash.ForCommand("k", "c", "v", "s");

        Assert.False(PayUHash.Matches(hash, new string('z', hash.Length)));
    }

    [Fact]
    public void ResponseInput_DoesNotPrintTheKeyOrThePayer()
    {
        var input = new PayUResponseHashInput("secretKey", "T1", "2.00", "p", "Jane", "jane@example.com", "success", ["", "", "", "", ""], null);

        var text = input.ToString();

        Assert.DoesNotContain("secretKey", text, StringComparison.Ordinal);
        Assert.DoesNotContain("Jane", text, StringComparison.Ordinal);
        Assert.DoesNotContain("jane@example.com", text, StringComparison.Ordinal);
    }
}
