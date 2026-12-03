using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>
/// Derives PayU's refund token (<c>var2</c>, at most 23 characters) from the host's stable refund id. The same refund id
/// always gives the same token, so a retried refund is recognised by PayU ("token already used") and never paid twice.
/// </summary>
internal static class PayURefundToken
{
    /// <summary>The longest token PayU accepts.</summary>
    public const int MaxLength = 23;

    /// <summary>The prefix that marks a token as made by this plugin.</summary>
    private const string Prefix = "hp";

    /// <summary>Derives the token.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <returns>A 23 character lowercase token.</returns>
    /// <exception cref="ArgumentException">The refund id is empty.</exception>
    public static string From(string refundId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(refundId);

        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(refundId));
        var hex = Convert.ToHexString(digest).ToLowerInvariant();
        return Prefix + hex[..(MaxLength - Prefix.Length)];
    }
}
