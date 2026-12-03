namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>The PayU India command API names and form fields the plugin uses.</summary>
internal static class PayUCommands
{
    /// <summary>Reads the state of one or more transactions by txnid.</summary>
    public const string VerifyPayment = "verify_payment";

    /// <summary>Refunds a captured transaction, or cancels one in the auth state, by its PayU id.</summary>
    public const string CancelRefundTransaction = "cancel_refund_transaction";

    /// <summary>
    /// Reads the progress of a refund or cancel request by the request id <c>cancel_refund_transaction</c> answered
    /// (PayU's refund status API).
    /// </summary>
    public const string CheckActionStatus = "check_action_status_txnid";

    /// <summary>The form field of the merchant key.</summary>
    public const string KeyField = "key";

    /// <summary>The form field of the command name.</summary>
    public const string CommandField = "command";

    /// <summary>The form field of the request hash.</summary>
    public const string HashField = "hash";

    /// <summary>The form field of the first argument.</summary>
    public const string Var1Field = "var1";

    /// <summary>The form field of the second argument.</summary>
    public const string Var2Field = "var2";

    /// <summary>The form field of the third argument.</summary>
    public const string Var3Field = "var3";
}
