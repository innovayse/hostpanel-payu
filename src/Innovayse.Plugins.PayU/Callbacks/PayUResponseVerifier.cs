using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Innovayse.Plugins.PayU.Checkout;
using Innovayse.Plugins.PayU.Configuration;
using Innovayse.Plugins.PayU.Security;

namespace Innovayse.Plugins.PayU.Callbacks;

/// <summary>
/// Checks a payment response PayU posted (the browser return or the webhook): the merchant key is this account's, the
/// transaction id is well formed and the reverse hash, recomputed with the salt, matches in constant time.
/// </summary>
internal static class PayUResponseVerifier
{
    /// <summary>How many user defined fields the reverse hash covers.</summary>
    private const int UserFieldCount = 5;

    /// <summary>Verifies a response and answers the transaction id it is about.</summary>
    /// <param name="fields">The posted fields.</param>
    /// <param name="settings">The plugin settings.</param>
    /// <returns>The verified txnid, or <see langword="null"/> when the response is not a genuine one for this account.</returns>
    public static string? Verify(IReadOnlyDictionary<string, string> fields, PayUSettings settings)
    {
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(settings);

        var key = Read(fields, PayUFormFields.Key);
        var transactionId = Read(fields, PayUFormFields.TransactionId);
        var received = Read(fields, PayUFormFields.Hash);
        var status = Read(fields, PayUFormFields.Status);
        if (key is null || received is null || status is null || !PayUText.IsTransactionId(transactionId))
        {
            return null;
        }

        // A response for another merchant account is refused before its hash is computed.
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key), Encoding.UTF8.GetBytes(settings.MerchantKey)))
        {
            return null;
        }

        var userFields = Enumerable.Range(1, UserFieldCount)
            .Select(i => Read(fields, PayUFormFields.UserFieldPrefix + i.ToString(CultureInfo.InvariantCulture)) ?? string.Empty)
            .ToList();
        var input = new PayUResponseHashInput(
            key,
            transactionId,
            Read(fields, PayUFormFields.Amount) ?? string.Empty,
            Read(fields, PayUFormFields.ProductInfo) ?? string.Empty,
            Read(fields, PayUFormFields.FirstName) ?? string.Empty,
            Read(fields, PayUFormFields.Email) ?? string.Empty,
            status,
            userFields,
            Read(fields, PayUFormFields.AdditionalCharges));

        return PayUHash.Matches(PayUHash.ForPaymentResponse(input, settings.Salt), received) ? transactionId : null;
    }

    /// <summary>Reads a field.</summary>
    /// <param name="fields">The posted fields.</param>
    /// <param name="name">The field name.</param>
    /// <returns>The value, or <see langword="null"/> when it is missing.</returns>
    private static string? Read(IReadOnlyDictionary<string, string> fields, string name)
    {
        return fields.TryGetValue(name, out var value) ? value : null;
    }
}
