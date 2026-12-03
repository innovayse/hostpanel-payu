namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>What <c>cancel_refund_transaction</c> answered.</summary>
/// <param name="Accepted">Whether PayU queued the refund (<c>status</c> 1).</param>
/// <param name="RequestId">The PayU request id of the refund, or <see langword="null"/> when PayU sent none.</param>
/// <param name="TokenAlreadyUsed">Whether PayU refused because the refund token was used before (a retry).</param>
internal sealed record PayURefundReply(bool Accepted, string? RequestId, bool TokenAlreadyUsed);
