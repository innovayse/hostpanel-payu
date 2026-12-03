namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>One transaction as <c>verify_payment</c> reports it, with only the members the plugin reads.</summary>
/// <param name="TransactionId">The merchant transaction id (txnid) PayU answered for.</param>
/// <param name="PayUId">The PayU payment id (<c>mihpayid</c>), or <see langword="null"/> when PayU has none.</param>
/// <param name="Status">The mapped PayU status (<c>success</c>, <c>failure</c>, <c>pending</c>, <c>Not Found</c>).</param>
/// <param name="UnmappedStatus">The detailed PayU status (<c>captured</c>, <c>auth</c>, <c>userCancelled</c> and so on).</param>
/// <param name="Amount">The amount text (<c>amt</c>), or <see langword="null"/> when PayU sent none.</param>
internal sealed record PayUTransaction(
    string TransactionId,
    string? PayUId,
    string Status,
    string? UnmappedStatus,
    string? Amount);
