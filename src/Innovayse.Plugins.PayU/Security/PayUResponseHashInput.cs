using Hostpanel.Sdk.Plugins.Diagnostics;

namespace Innovayse.Plugins.PayU.Security;

/// <summary>
/// The values of a PayU payment response that its hash covers, exactly as PayU sent them. The key and the payer's details
/// print as <c>***</c>.
/// </summary>
/// <param name="Key">The merchant key.</param>
/// <param name="TransactionId">The transaction id (txnid).</param>
/// <param name="Amount">The amount text.</param>
/// <param name="ProductInfo">The product description.</param>
/// <param name="FirstName">The payer's first name.</param>
/// <param name="Email">The payer's e-mail address.</param>
/// <param name="Status">The payment status.</param>
/// <param name="UserFields">udf1 to udf5, in that order.</param>
/// <param name="AdditionalCharges">The additional charges, or <see langword="null"/> when PayU sent none.</param>
internal sealed partial record PayUResponseHashInput(
    [property: SecretMember] string Key,
    string TransactionId,
    string Amount,
    string ProductInfo,
    [property: SecretMember] string FirstName,
    [property: SecretMember] string Email,
    string Status,
    IReadOnlyList<string> UserFields,
    string? AdditionalCharges);
