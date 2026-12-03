namespace Innovayse.Plugins.PayU.Checkout;

/// <summary>The field names of the PayU hosted checkout request and of the payment response PayU posts back.</summary>
internal static class PayUFormFields
{
    /// <summary>The merchant key.</summary>
    public const string Key = "key";

    /// <summary>The merchant transaction id.</summary>
    public const string TransactionId = "txnid";

    /// <summary>The amount as decimal text.</summary>
    public const string Amount = "amount";

    /// <summary>The product description.</summary>
    public const string ProductInfo = "productinfo";

    /// <summary>The payer's first name.</summary>
    public const string FirstName = "firstname";

    /// <summary>The payer's e-mail address.</summary>
    public const string Email = "email";

    /// <summary>The payer's phone number.</summary>
    public const string Phone = "phone";

    /// <summary>Where PayU posts a successful result.</summary>
    public const string SuccessUrl = "surl";

    /// <summary>Where PayU posts a failed result.</summary>
    public const string FailureUrl = "furl";

    /// <summary>The SHA-512 hash.</summary>
    public const string Hash = "hash";

    /// <summary>The payment status in a response.</summary>
    public const string Status = "status";

    /// <summary>Additional charges in a response, part of its hash when present.</summary>
    public const string AdditionalCharges = "additional_charges";

    /// <summary>The prefix of the user defined fields udf1 to udf5.</summary>
    public const string UserFieldPrefix = "udf";
}
