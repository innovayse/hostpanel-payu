namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>
/// PayU answered something the plugin cannot use: an error status, a body that is not the documented JSON, or a refusal.
/// The message is written by the plugin and never carries PayU's own text, a credential or a payer detail.
/// </summary>
public sealed class PayUGatewayException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="PayUGatewayException"/> class.</summary>
    /// <param name="message">A fixed sentence describing the failure.</param>
    public PayUGatewayException(string message)
        : base(message)
    {
    }
}
