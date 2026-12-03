using System.Globalization;
using Hostpanel.Sdk.Plugins.Payment;
using Innovayse.Plugins.PayU.Callbacks;
using Innovayse.Plugins.PayU.Configuration;
using Innovayse.Plugins.PayU.Gateway;
using Innovayse.Plugins.PayU.Security;

namespace Innovayse.Plugins.PayU.Checkout;

/// <summary>
/// Builds the signed form the payer's browser posts to the PayU hosted checkout (<c>_payment</c>). The success and failure
/// addresses are the plugin's own <c>/return</c> callback, which verifies PayU's answer before anything else happens.
/// </summary>
internal static class PayUCheckoutForm
{
    /// <summary>The longest product description sent; PayU documents the field as free text.</summary>
    private const int MaxProductInfoLength = 100;

    /// <summary>The longest first name sent.</summary>
    private const int MaxFirstNameLength = 60;

    /// <summary>The longest e-mail address sent.</summary>
    private const int MaxEmailLength = 254;

    /// <summary>The longest phone number sent.</summary>
    private const int MaxPhoneLength = 20;

    /// <summary>
    /// The first name sent when the host knows none. PayU requires a non-empty first name; it is shown on the hosted page
    /// only and is not part of any decision.
    /// </summary>
    private const string FallbackFirstName = "Customer";

    /// <summary>The product description sent when the invoice has none; <c>{0}</c> is the order number.</summary>
    private const string FallbackProductInfo = "Invoice {0}";

    /// <summary>Builds the form.</summary>
    /// <param name="instruction">The payment to start.</param>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <returns>The form to post to the hosted checkout.</returns>
    /// <exception cref="ArgumentException">The instruction cannot be sent to PayU.</exception>
    public static PaymentFormPost Build(PaymentInstruction instruction, PayUSettings settings, PayUEndpoints endpoints)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(endpoints);

        if (!PayUText.IsTransactionId(instruction.OrderNumber))
        {
            throw new ArgumentException(
                "The order number must be 1 to 25 letters, digits, hyphens or underscores to be a PayU transaction id.",
                nameof(instruction));
        }

        if (instruction.AmountMinor <= 0)
        {
            throw new ArgumentException("The amount must be positive.", nameof(instruction));
        }

        if (!PayUText.IsEmail(instruction.PayerEmail, MaxEmailLength))
        {
            throw new ArgumentException("PayU requires the payer's e-mail address, and the one given cannot be sent.", nameof(instruction));
        }

        var returnAddress = CallbackAddress(instruction.CallbackBaseUrl);
        var amount = PluginMoney.ToDecimalText(instruction.AmountMinor, PayUStatusMapper.RupeeNumeric);
        var productInfo = PayUText.Clean(instruction.Description, MaxProductInfoLength);
        if (productInfo.Length == 0)
        {
            productInfo = string.Format(CultureInfo.InvariantCulture, FallbackProductInfo, instruction.OrderNumber);
        }

        var firstName = PayUText.Clean(instruction.PayerName, MaxFirstNameLength);
        if (firstName.Length == 0)
        {
            firstName = FallbackFirstName;
        }

        var email = instruction.PayerEmail;
        var hash = PayUHash.ForPaymentRequest(
            settings.MerchantKey, instruction.OrderNumber, amount, productInfo, firstName, email, settings.Salt);

        var fields = new List<KeyValuePair<string, string>>
        {
            new(PayUFormFields.Key, settings.MerchantKey),
            new(PayUFormFields.TransactionId, instruction.OrderNumber),
            new(PayUFormFields.Amount, amount),
            new(PayUFormFields.ProductInfo, productInfo),
            new(PayUFormFields.FirstName, firstName),
            new(PayUFormFields.Email, email),
            new(PayUFormFields.SuccessUrl, returnAddress),
            new(PayUFormFields.FailureUrl, returnAddress),
            new(PayUFormFields.Hash, hash),
        };

        var phone = PayUText.Clean(instruction.PayerPhone, MaxPhoneLength);
        if (phone.Length > 0)
        {
            fields.Add(new(PayUFormFields.Phone, phone));
        }

        return new PaymentFormPost(endpoints.Checkout.AbsoluteUri, fields);
    }

    /// <summary>The address PayU posts the payment result to: the plugin's <c>/return</c> callback route.</summary>
    /// <param name="callbackBaseUrl">The base address of the plugin's callback routes, from the host.</param>
    /// <returns>The absolute https address.</returns>
    /// <exception cref="ArgumentException">The host gave no https base address.</exception>
    private static string CallbackAddress(string? callbackBaseUrl)
    {
        if (!Uri.TryCreate(callbackBaseUrl, UriKind.Absolute, out var baseUri)
            || baseUri.Scheme != Uri.UriSchemeHttps
            || baseUri.UserInfo.Length != 0)
        {
            throw new ArgumentException(
                "PayU needs the host's public https callback address (PaymentInstruction.CallbackBaseUrl, host 0.12.0 or later).",
                nameof(callbackBaseUrl));
        }

        return baseUri.AbsoluteUri.TrimEnd('/') + PayUCallbackRoutes.Return;
    }
}
