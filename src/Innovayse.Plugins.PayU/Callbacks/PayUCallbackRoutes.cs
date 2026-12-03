namespace Innovayse.Plugins.PayU.Callbacks;

/// <summary>The callback routes declared under <c>api.callbacks</c> in <c>plugin.json</c>.</summary>
internal static class PayUCallbackRoutes
{
    /// <summary>Where the payer's browser lands from the hosted checkout (PayU's <c>surl</c> and <c>furl</c>).</summary>
    public const string Return = "/return";

    /// <summary>Where PayU's server to server payment webhook is configured to post.</summary>
    public const string Webhook = "/webhook";
}
