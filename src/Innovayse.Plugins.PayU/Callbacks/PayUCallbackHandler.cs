using System.Text;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Host;
using Innovayse.Plugins.PayU.Configuration;
using Innovayse.Plugins.PayU.Sessions;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.PayU.Callbacks;

/// <summary>
/// Answers the public callback routes. A callback is a hint, never proof: after the response is verified the plugin only
/// asks the host to read the order, and the host then calls <c>GetStatusAsync</c>, which asks PayU itself. So a repeated
/// callback is harmless, and a forged or altered one is refused before it reaches anything.
/// </summary>
internal sealed class PayUCallbackHandler
{
    /// <summary>The status of an acknowledged webhook.</summary>
    private const int Ok = 200;

    /// <summary>The media type of the webhook acknowledgement.</summary>
    private const string PlainText = "text/plain";

    /// <summary>The status of a refused callback.</summary>
    private const int BadRequest = 400;

    /// <summary>The status answered when the plugin is not configured.</summary>
    private const int ServiceUnavailable = 503;

    /// <summary>The status of an unknown route.</summary>
    private const int NotFound = 404;

    /// <summary>The problem code of a response that failed verification.</summary>
    private const string InvalidResponseCode = "payu_invalid_response";

    /// <summary>The problem code when the plugin has no valid settings.</summary>
    private const string NotConfiguredCode = "payu_not_configured";

    /// <summary>The problem code of an unknown route.</summary>
    private const string RouteNotFoundCode = "route_not_found";

    /// <summary>Where the payer goes when the plugin no longer knows the invoice's return page: the host's home page.</summary>
    private const string FallbackLocation = "/";

    /// <summary>The plain acknowledgement of a webhook.</summary>
    private static readonly byte[] WebhookAcknowledgement = Encoding.ASCII.GetBytes("OK");

    /// <summary>What the plugin remembers between calls.</summary>
    private readonly PayUSessionStore _sessions;

    /// <summary>Structured logger.</summary>
    private readonly ILogger _logger;

    /// <summary>Initializes a new instance of the <see cref="PayUCallbackHandler"/> class.</summary>
    /// <param name="sessions">What the plugin remembers between calls.</param>
    /// <param name="logger">Structured logger.</param>
    public PayUCallbackHandler(PayUSessionStore sessions, ILogger logger)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(logger);
        _sessions = sessions;
        _logger = logger;
    }

    /// <summary>Handles one callback.</summary>
    /// <param name="call">The call.</param>
    /// <param name="settings">The plugin settings, or <see langword="null"/> when they are not valid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    public async Task<PluginReply> HandleAsync(PluginCall call, PayUSettings? settings, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);

        var isReturn = call.Route == PayUCallbackRoutes.Return;
        var isWebhook = call.Route == PayUCallbackRoutes.Webhook;
        if (call.Area != PluginArea.Callback || call.Method != PluginRouteMethod.Post || !(isReturn || isWebhook))
        {
            return PluginReply.Problem(NotFound, RouteNotFoundCode);
        }

        if (settings is null)
        {
            return PluginReply.Problem(ServiceUnavailable, NotConfiguredCode);
        }

        var fields = PayUFormBody.TryParse(call.ContentType, call.Body);
        var transactionId = fields is null ? null : PayUResponseVerifier.Verify(fields, settings);
        if (transactionId is null)
        {
            _logger.LogWarning("PayU callback on {Route} refused: the response failed verification.", call.Route);
            return PluginReply.Problem(BadRequest, InvalidResponseCode);
        }

        if (call.Host is IPluginHostPaymentApi payments)
        {
            await payments.RequestOrderReadAsync(transactionId, ct);
        }

        _logger.LogInformation("PayU callback on {Route} verified for transaction {TransactionId}.", call.Route, transactionId);
        if (isWebhook)
        {
            return PluginReply.Raw(Ok, WebhookAcknowledgement, PlainText);
        }

        return await RedirectToReturnAsync(transactionId, ct);
    }

    /// <summary>Sends the payer back to the host's return page stored when the payment was created.</summary>
    /// <param name="transactionId">The verified txnid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The redirect.</returns>
    private async Task<PluginReply> RedirectToReturnAsync(string transactionId, CancellationToken ct)
    {
        var location = await _sessions.GetReturnAsync(transactionId, ct);
        if (location is not null)
        {
            try
            {
                return PluginReply.Redirect(location);
            }
            catch (ArgumentException)
            {
                _logger.LogWarning("PayU return for transaction {TransactionId} has a stored address the host refuses.", transactionId);
            }
        }

        return PluginReply.Redirect(FallbackLocation);
    }
}
