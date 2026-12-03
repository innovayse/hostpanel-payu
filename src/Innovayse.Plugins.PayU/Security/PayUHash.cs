using System.Security.Cryptography;
using System.Text;

namespace Innovayse.Plugins.PayU.Security;

/// <summary>
/// The SHA-512 hashes PayU India signs requests and answers with: a lowercase hex digest of the pipe separated values
/// with the merchant salt mixed in. The formulas are the ones PayU documents (see the README of this repository).
/// </summary>
internal static class PayUHash
{
    /// <summary>The separator PayU puts between the hashed values.</summary>
    private const char Separator = '|';

    /// <summary>How many user defined fields (udf1 to udf5) the hashes carry.</summary>
    private const int UserFieldCount = 5;

    /// <summary>How many reserved empty positions follow the user defined fields.</summary>
    private const int ReservedFieldCount = 5;

    /// <summary>
    /// The hash of a hosted checkout request:
    /// <c>sha512(key|txnid|amount|productinfo|firstname|email|udf1|udf2|udf3|udf4|udf5||||||SALT)</c>. The plugin sends no
    /// user defined fields, so they are empty.
    /// </summary>
    /// <param name="key">The merchant key.</param>
    /// <param name="transactionId">The transaction id (txnid).</param>
    /// <param name="amount">The amount as decimal text.</param>
    /// <param name="productInfo">The product description.</param>
    /// <param name="firstName">The payer's first name.</param>
    /// <param name="email">The payer's e-mail address.</param>
    /// <param name="salt">The merchant salt.</param>
    /// <returns>The lowercase hex digest.</returns>
    public static string ForPaymentRequest(
        string key, string transactionId, string amount, string productInfo, string firstName, string email, string salt)
    {
        var values = new List<string> { key, transactionId, amount, productInfo, firstName, email };
        values.AddRange(Enumerable.Repeat(string.Empty, UserFieldCount + ReservedFieldCount));
        values.Add(salt);
        return Compute(values);
    }

    /// <summary>
    /// The hash PayU puts on a payment response (the browser return and the webhook):
    /// <c>sha512(SALT|status||||||udf5|udf4|udf3|udf2|udf1|email|firstname|productinfo|amount|txnid|key)</c>, prefixed with
    /// <c>additional_charges|</c> when PayU reports additional charges.
    /// </summary>
    /// <param name="response">The values of the response.</param>
    /// <param name="salt">The merchant salt.</param>
    /// <returns>The lowercase hex digest.</returns>
    public static string ForPaymentResponse(PayUResponseHashInput response, string salt)
    {
        ArgumentNullException.ThrowIfNull(response);

        var values = new List<string>();
        if (!string.IsNullOrEmpty(response.AdditionalCharges))
        {
            values.Add(response.AdditionalCharges);
        }

        values.Add(salt);
        values.Add(response.Status);
        values.AddRange(Enumerable.Repeat(string.Empty, ReservedFieldCount));
        values.AddRange(response.UserFields.Reverse());
        values.Add(response.Email);
        values.Add(response.FirstName);
        values.Add(response.ProductInfo);
        values.Add(response.Amount);
        values.Add(response.TransactionId);
        values.Add(response.Key);
        return Compute(values);
    }

    /// <summary>The hash of a command API request: <c>sha512(key|command|var1|salt)</c>.</summary>
    /// <param name="key">The merchant key.</param>
    /// <param name="command">The command name.</param>
    /// <param name="firstArgument">The value of <c>var1</c>.</param>
    /// <param name="salt">The merchant salt.</param>
    /// <returns>The lowercase hex digest.</returns>
    public static string ForCommand(string key, string command, string firstArgument, string salt)
    {
        return Compute([key, command, firstArgument, salt]);
    }

    /// <summary>
    /// Compares a received hash with the expected one in constant time. The received text is compared case-insensitively
    /// as hex, and a value that is not hex of the right length never matches.
    /// </summary>
    /// <param name="expectedHex">The hash the plugin computed.</param>
    /// <param name="receivedHex">The hash that came with the message.</param>
    /// <returns><see langword="true"/> when they are the same digest.</returns>
    public static bool Matches(string expectedHex, string? receivedHex)
    {
        ArgumentNullException.ThrowIfNull(expectedHex);
        if (receivedHex is null || receivedHex.Length != expectedHex.Length)
        {
            return false;
        }

        byte[] received;
        try
        {
            received = Convert.FromHexString(receivedHex);
        }
        catch (FormatException)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(Convert.FromHexString(expectedHex), received);
    }

    /// <summary>Joins the values with the separator and answers the lowercase hex SHA-512 of their UTF-8 bytes.</summary>
    /// <param name="values">The values in order.</param>
    /// <returns>The lowercase hex digest.</returns>
    private static string Compute(IEnumerable<string> values)
    {
        var digest = SHA512.HashData(Encoding.UTF8.GetBytes(string.Join(Separator, values)));
        return Convert.ToHexString(digest).ToLowerInvariant();
    }
}
