using System.Diagnostics.CodeAnalysis;
using System.Text;
using System.Text.RegularExpressions;

namespace Innovayse.Plugins.PayU.Checkout;

/// <summary>
/// Cleans the free text the plugin sends to the hosted checkout. The hash joins values with <c>|</c>, so no value may
/// contain one; control characters are dropped and the length is bounded.
/// </summary>
internal static partial class PayUText
{
    /// <summary>The longest transaction id PayU accepts.</summary>
    public const int MaxTransactionIdLength = 25;

    /// <summary>
    /// Cleans a display text: drops the hash separator and control characters, collapses white space and cuts it to a length.
    /// </summary>
    /// <param name="value">The text, or <see langword="null"/>.</param>
    /// <param name="maxLength">The longest result.</param>
    /// <returns>The cleaned text, empty when nothing is left.</returns>
    public static string Clean(string? value, int maxLength)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c == '|' || char.IsControl(c))
            {
                builder.Append(' ');
                continue;
            }

            builder.Append(c);
        }

        var collapsed = WhiteSpace().Replace(builder.ToString(), " ").Trim();
        return collapsed.Length <= maxLength ? collapsed : collapsed[..maxLength].TrimEnd();
    }

    /// <summary>Whether a text is a transaction id PayU accepts: 1 to 25 letters, digits, hyphens or underscores.</summary>
    /// <param name="value">The text.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    public static bool IsTransactionId([NotNullWhen(true)] string? value)
    {
        return value is not null && TransactionId().IsMatch(value);
    }

    /// <summary>Whether an e-mail address can be sent: bounded, one <c>@</c>, no separator, white space or control character.</summary>
    /// <param name="value">The address.</param>
    /// <param name="maxLength">The longest address accepted.</param>
    /// <returns><see langword="true"/> when it can.</returns>
    public static bool IsEmail([NotNullWhen(true)] string? value, int maxLength)
    {
        return value is not null
            && value.Length <= maxLength
            && value.Count(c => c == '@') == 1
            && !value.StartsWith('@')
            && !value.EndsWith('@')
            && !value.Any(c => c == '|' || char.IsControl(c) || char.IsWhiteSpace(c));
    }

    /// <summary>A run of white space.</summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"\s+", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex WhiteSpace();

    /// <summary>A PayU transaction id.</summary>
    /// <returns>The expression.</returns>
    [GeneratedRegex(@"\A[A-Za-z0-9_-]{1,25}\z", RegexOptions.CultureInvariant, matchTimeoutMilliseconds: 100)]
    private static partial Regex TransactionId();
}
