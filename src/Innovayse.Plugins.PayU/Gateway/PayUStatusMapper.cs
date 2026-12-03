using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;

namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>
/// Maps a PayU transaction to <see cref="GatewayPaymentStatus"/>. Only a captured payment whose id, PayU id and amount
/// are all present and readable is <see cref="GatewayPaymentState.Paid"/>; anything the plugin cannot confirm is
/// <see cref="GatewayPaymentState.Pending"/>, never paid.
/// </summary>
internal static class PayUStatusMapper
{
    /// <summary>The ISO 4217 numeric code of the Indian rupee, the currency of PayU India.</summary>
    public const string RupeeNumeric = "356";

    /// <summary>The raw status reported when PayU could not be asked or its answer could not be confirmed.</summary>
    public const string UnverifiedRawStatus = "unverified";

    /// <summary>The mapped PayU status of a successful transaction.</summary>
    private const string SuccessStatus = "success";

    /// <summary>The mapped PayU status of a failed transaction.</summary>
    private const string FailureStatus = "failure";

    /// <summary>The detailed status of funds that PayU captured.</summary>
    private const string CapturedStatus = "captured";

    /// <summary>Answers the status of a transaction that could not be read or confirmed.</summary>
    /// <returns>A pending status with no transaction id.</returns>
    public static GatewayPaymentStatus Unverified()
    {
        return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, UnverifiedRawStatus);
    }

    /// <summary>Maps a transaction reported by <c>verify_payment</c>.</summary>
    /// <param name="transaction">The transaction, or <see langword="null"/> when PayU did not report it.</param>
    /// <param name="expectedTransactionId">The txnid that was asked for.</param>
    /// <returns>The mapped status.</returns>
    public static GatewayPaymentStatus Map(PayUTransaction? transaction, string expectedTransactionId)
    {
        if (transaction is null || !string.Equals(transaction.TransactionId, expectedTransactionId, StringComparison.Ordinal))
        {
            return Unverified();
        }

        var raw = transaction.UnmappedStatus is null ? transaction.Status : $"{transaction.Status}/{transaction.UnmappedStatus}";
        if (string.Equals(transaction.Status, FailureStatus, StringComparison.OrdinalIgnoreCase))
        {
            return new GatewayPaymentStatus(GatewayPaymentState.Declined, transaction.PayUId, raw);
        }

        // "success" with "auth" is authorised but not captured, so it is still pending.
        var captured = string.Equals(transaction.Status, SuccessStatus, StringComparison.OrdinalIgnoreCase)
            && string.Equals(transaction.UnmappedStatus, CapturedStatus, StringComparison.OrdinalIgnoreCase);
        if (!captured)
        {
            // "pending", "Not Found" (the payer has not reached PayU yet) and any status PayU adds later stay pending.
            return new GatewayPaymentStatus(GatewayPaymentState.Pending, null, raw);
        }

        if (transaction.PayUId is null || !TryReadAmount(transaction.Amount, out var amountMinor))
        {
            return Unverified();
        }

        return new GatewayPaymentStatus(GatewayPaymentState.Paid, transaction.PayUId, raw, amountMinor, RupeeNumeric);
    }

    /// <summary>Reads PayU's amount text in rupee minor units.</summary>
    /// <param name="text">The amount text.</param>
    /// <param name="amountMinor">The amount in paise.</param>
    /// <returns><see langword="true"/> when the text is a positive amount.</returns>
    private static bool TryReadAmount(string? text, out long amountMinor)
    {
        amountMinor = 0;
        if (text is null)
        {
            return false;
        }

        try
        {
            amountMinor = PluginMoney.ToMinorUnits(text, RupeeNumeric);
        }
        catch (Exception ex) when (ex is FormatException or OverflowException)
        {
            return false;
        }

        return amountMinor > 0;
    }
}
