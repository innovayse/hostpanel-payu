namespace Innovayse.Plugins.PayU.Configuration;

/// <summary>The PayU addresses of one region and environment.</summary>
/// <param name="Checkout">The hosted checkout the payer's browser posts the payment form to (<c>_payment</c>).</param>
/// <param name="PostService">The server to server command API (<c>verify_payment</c>, <c>cancel_refund_transaction</c>).</param>
internal sealed record PayUEndpoints(Uri Checkout, Uri PostService)
{
    /// <summary>PayU India test checkout.</summary>
    private static readonly Uri IndiaTestCheckout = new("https://test.payu.in/_payment");

    /// <summary>PayU India production checkout.</summary>
    private static readonly Uri IndiaLiveCheckout = new("https://secure.payu.in/_payment");

    /// <summary>PayU India test command API.</summary>
    private static readonly Uri IndiaTestPostService = new("https://test.payu.in/merchant/postservice.php?form=2");

    /// <summary>PayU India production command API.</summary>
    private static readonly Uri IndiaLivePostService = new("https://info.payu.in/merchant/postservice.php?form=2");

    /// <summary>Answers the addresses PayU documents for a region and an environment.</summary>
    /// <param name="region">The region.</param>
    /// <param name="environment">The environment.</param>
    /// <returns>The addresses.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The pair has no PayU endpoints.</exception>
    public static PayUEndpoints For(PayURegion region, PayUEnvironment environment)
    {
        return (region, environment) switch
        {
            (PayURegion.India, PayUEnvironment.Test) => new PayUEndpoints(IndiaTestCheckout, IndiaTestPostService),
            (PayURegion.India, PayUEnvironment.Live) => new PayUEndpoints(IndiaLiveCheckout, IndiaLivePostService),
            _ => throw new ArgumentOutOfRangeException(nameof(region), region, "The region and environment have no PayU endpoints."),
        };
    }
}
