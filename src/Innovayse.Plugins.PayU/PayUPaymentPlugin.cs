using Hostpanel.Sdk.Base;
using Hostpanel.Sdk.Plugins.Endpoints;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Callbacks;
using Innovayse.Plugins.PayU.Checkout;
using Innovayse.Plugins.PayU.Configuration;
using Innovayse.Plugins.PayU.Gateway;
using Innovayse.Plugins.PayU.Sessions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.PayU;

/// <summary>
/// PayU payment gateway (PayU India hosted checkout). The payer's browser posts a signed form to PayU; PayU posts the
/// signed result back to the plugin's <c>/return</c> callback (and to <c>/webhook</c> when configured), which verifies it
/// and asks the host to read the order. Whether an invoice is paid is decided only by <see cref="GetStatusAsync"/>, which
/// asks PayU's <c>verify_payment</c> directly; anything that cannot be confirmed is reported as pending, never as paid.
/// </summary>
/// <remarks>
/// The invoice's order number is PayU's transaction id (txnid), so a retried session creation reuses the same id and a
/// repeated callback only repeats a read. An open PayU session cannot be cancelled through the API (PayU's cancel only
/// voids an authorised payment), so the plugin does not implement <see cref="IPaymentCancelPlugin"/>, and PayU India has
/// no saved methods on this integration, so it does not implement stored credentials either.
/// </remarks>
public sealed class PayUPaymentPlugin : PaymentGatewayBase, IPaymentRefundStatePlugin, IPluginEndpoints
{
    /// <summary>The plugin id in <c>plugin.json</c>, the middle segment of its configuration keys.</summary>
    public const string PluginId = "payu";

    /// <summary>The message of a call made while the settings are missing or not valid.</summary>
    private const string NotConfiguredMessage = "The PayU plugin is not configured: set the merchant key, the salt, the region and the environment.";

    /// <summary>Calls the PayU command API.</summary>
    private readonly PayUClient _client;

    /// <summary>What the plugin remembers between calls.</summary>
    private readonly PayUSessionStore _sessions;

    /// <summary>Answers the public callback routes.</summary>
    private readonly PayUCallbackHandler _callbacks;

    /// <summary>Answers the PayU addresses of a region and environment.</summary>
    private readonly Func<PayURegion, PayUEnvironment, PayUEndpoints> _endpoints;

    /// <summary>Initializes a new instance of the <see cref="PayUPaymentPlugin"/> class. The host calls this constructor.</summary>
    /// <param name="configuration">The plugin's configuration, composed by the host.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Makes the HTTP clients that call PayU.</param>
    /// <param name="store">The plugin wide store the host provides.</param>
    /// <param name="timeProvider">The clock the request deadlines run on.</param>
    public PayUPaymentPlugin(
        IConfiguration configuration,
        ILogger<PayUPaymentPlugin> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store,
        TimeProvider timeProvider)
        : this(configuration, logger, httpClientFactory, store, timeProvider, PayUEndpoints.For)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="PayUPaymentPlugin"/> class with the PayU addresses given.</summary>
    /// <param name="configuration">The plugin's configuration.</param>
    /// <param name="logger">Structured logger.</param>
    /// <param name="httpClientFactory">Makes the HTTP clients that call PayU.</param>
    /// <param name="store">The plugin wide store.</param>
    /// <param name="timeProvider">The clock the request deadlines run on.</param>
    /// <param name="endpoints">Answers the PayU addresses of a region and environment; tests point it at a stub server.</param>
    internal PayUPaymentPlugin(
        IConfiguration configuration,
        ILogger<PayUPaymentPlugin> logger,
        IHttpClientFactory httpClientFactory,
        IPluginStore store,
        TimeProvider timeProvider,
        Func<PayURegion, PayUEnvironment, PayUEndpoints> endpoints)
        : base(PluginId, configuration, logger)
    {
        ArgumentNullException.ThrowIfNull(endpoints);
        _client = new PayUClient(httpClientFactory, new PluginHttp(timeProvider));
        _sessions = new PayUSessionStore(store);
        _callbacks = new PayUCallbackHandler(_sessions, logger);
        _endpoints = endpoints;
    }

    /// <summary>Gets the currency PayU India charges in: the Indian rupee (ISO 4217 numeric 356).</summary>
    public string CurrencyCode => PayUStatusMapper.RupeeNumeric;

    /// <summary>Accepts only the rupee, the one currency a PayU India hosted checkout account settles in.</summary>
    /// <param name="currencyNumeric">ISO 4217 numeric code of the invoice currency.</param>
    /// <returns><see langword="true"/> for 356 (INR).</returns>
    public bool AcceptsCurrency(string currencyNumeric)
    {
        return string.Equals(currencyNumeric, CurrencyCode, StringComparison.Ordinal);
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The plugin is not configured.</exception>
    /// <exception cref="ArgumentException">The instruction cannot be sent to PayU.</exception>
    public async Task<PaymentSession> CreatePaymentAsync(PaymentInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        var settings = RequireSettings();
        var endpoints = _endpoints(settings.Region, settings.Environment);

        if (!IsHostReturnAddress(instruction.ReturnUrl))
        {
            throw new ArgumentException("The return address must be an absolute https address.", nameof(instruction));
        }

        RequireRupee(instruction.Currency);
        var form = PayUCheckoutForm.Build(instruction, settings, endpoints);

        // Stored before the payer leaves: the /return callback redirects only to this address, never to one from the request.
        await _sessions.SaveReturnAsync(instruction.OrderNumber, instruction.ReturnUrl, ct);

        Logger.LogInformation("PayU checkout session created for transaction {TransactionId}.", instruction.OrderNumber);
        return new PaymentSession(instruction.OrderNumber, form.Action, form);
    }

    /// <inheritdoc />
    public async Task<GatewayPaymentStatus> GetStatusAsync(string gatewayOrderId, CancellationToken ct)
    {
        if (!PayUText.IsTransactionId(gatewayOrderId))
        {
            return PayUStatusMapper.Unverified();
        }

        var settings = ReadSettings();
        if (settings is null)
        {
            Logger.LogWarning("PayU status of transaction {TransactionId} not read: the plugin is not configured.", gatewayOrderId);
            return PayUStatusMapper.Unverified();
        }

        try
        {
            var transaction = await _client.VerifyAsync(settings, _endpoints(settings.Region, settings.Environment), gatewayOrderId, ct);
            var status = PayUStatusMapper.Map(transaction, gatewayOrderId);
            Logger.LogInformation(
                "PayU transaction {TransactionId} read as {State} ({RawStatus}).", gatewayOrderId, status.State, status.RawStatus);
            return status;
        }
        catch (Exception ex) when (ex is PluginHttpException or PayUGatewayException)
        {
            // Unreachable or unreadable: never paid. The host reads pending orders again later.
            Logger.LogWarning("PayU status of transaction {TransactionId} could not be confirmed: {Reason}", gatewayOrderId, ex.Message);
            return PayUStatusMapper.Unverified();
        }
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The plugin is not configured, or PayU has no payment for the order.</exception>
    /// <exception cref="PayUGatewayException">PayU refused the refund or answered something unreadable.</exception>
    /// <exception cref="PluginHttpException">PayU could not be reached.</exception>
    public async Task<string> RefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        return await SendRefundAsync(instruction, ct);
    }

    /// <inheritdoc />
    /// <remarks>PayU only queues a refund, so it is reported as pending until <see cref="GetRefundStateAsync"/> reads it settled.</remarks>
    public async Task<PaymentRefundResult> StartRefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        return PaymentRefundResult.Pending(await SendRefundAsync(instruction, ct));
    }

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">The plugin is not configured, or the reference is not a PayU refund request id.</exception>
    /// <exception cref="PayUGatewayException">PayU has no readable record of the refund, so its state is unknown.</exception>
    public async Task<PaymentRefundResult> GetRefundStateAsync(
        RefundInstruction instruction, string gatewayReference, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentException.ThrowIfNullOrWhiteSpace(gatewayReference);
        var settings = RequireSettings();

        // Without a PayU request id (the refund was recognised only by its token) the state cannot be read; the host asks again.
        if (!gatewayReference.All(char.IsAsciiDigit))
        {
            throw new InvalidOperationException("The refund reference is not a PayU refund request id, so its state cannot be read.");
        }

        var state = await _client.CheckRefundAsync(settings, _endpoints(settings.Region, settings.Environment), gatewayReference, ct);
        return state switch
        {
            PaymentRefundState.Completed => PaymentRefundResult.Completed(gatewayReference),
            PaymentRefundState.Failed => PaymentRefundResult.Failed(gatewayReference),
            _ => PaymentRefundResult.Pending(gatewayReference),
        };
    }

    /// <summary>Sends a refund once: the host's refund id gives the PayU token, and a reference stored earlier is answered without a call.</summary>
    /// <param name="instruction">The refund.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The PayU refund request id, or the token when only the token is known.</returns>
    private async Task<string> SendRefundAsync(RefundInstruction instruction, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        RequireRupee(instruction.Currency);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(instruction.AmountMinor);
        ArgumentOutOfRangeException.ThrowIfNegative(instruction.AlreadyRefundedMinor);
        if (!PayUText.IsTransactionId(instruction.GatewayOrderId))
        {
            throw new ArgumentException("The gateway order id is not a PayU transaction id.", nameof(instruction));
        }

        var settings = RequireSettings();
        var endpoints = _endpoints(settings.Region, settings.Environment);
        var token = PayURefundToken.From(instruction.RefundId);

        var known = await _sessions.GetRefundAsync(token, ct);
        if (known is not null)
        {
            return known;
        }

        var payUId = instruction.TransactionId ?? await ReadPayUIdAsync(settings, endpoints, instruction.GatewayOrderId, ct);
        var amount = PluginMoney.ToDecimalText(instruction.AmountMinor, PayUStatusMapper.RupeeNumeric);
        var reply = await _client.RefundAsync(settings, endpoints, payUId, token, amount, ct);

        if (reply.TokenAlreadyUsed)
        {
            // PayU already holds a refund under this token: the earlier attempt went through. The token identifies it.
            Logger.LogInformation("PayU refund {Token} of transaction {TransactionId} was sent before.", token, instruction.GatewayOrderId);
            return token;
        }

        if (!reply.Accepted)
        {
            Logger.LogWarning("PayU refused refund {Token} of transaction {TransactionId}.", token, instruction.GatewayOrderId);
            throw new PayUGatewayException("PayU refused the refund.");
        }

        var reference = reply.RequestId ?? token;
        await _sessions.SaveRefundAsync(token, reference, ct);
        Logger.LogInformation("PayU refund {Token} of transaction {TransactionId} queued.", token, instruction.GatewayOrderId);
        return reference;
    }

    /// <inheritdoc />
    public async Task<PluginReply> HandleAsync(PluginCall call, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(call);
        return await _callbacks.HandleAsync(call, ReadSettings(), ct);
    }

    /// <summary>Refuses a currency other than the rupee, before anything is sent to PayU. A null is an older host: the rupee.</summary>
    /// <param name="currencyNumeric">The ISO 4217 numeric code the host named, or <see langword="null"/>.</param>
    /// <exception cref="ArgumentException">The currency is not 356.</exception>
    private static void RequireRupee(string? currencyNumeric)
    {
        if (currencyNumeric is not null && !string.Equals(currencyNumeric, PayUStatusMapper.RupeeNumeric, StringComparison.Ordinal))
        {
            throw new ArgumentException("PayU India settles only in Indian rupees (356).", nameof(currencyNumeric));
        }
    }

    /// <summary>Whether an address is one the host's return page can have: absolute https without user info.</summary>
    /// <param name="address">The address.</param>
    /// <returns><see langword="true"/> when it is.</returns>
    private static bool IsHostReturnAddress(string? address)
    {
        return Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme == Uri.UriSchemeHttps
            && uri.UserInfo.Length == 0;
    }

    /// <summary>Reads the PayU payment id of a paid order, for a refund the host holds no transaction id for.</summary>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <param name="transactionId">The txnid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The PayU id.</returns>
    /// <exception cref="InvalidOperationException">PayU reports no captured payment for the order.</exception>
    private async Task<string> ReadPayUIdAsync(
        PayUSettings settings, PayUEndpoints endpoints, string transactionId, CancellationToken ct)
    {
        var status = PayUStatusMapper.Map(await _client.VerifyAsync(settings, endpoints, transactionId, ct), transactionId);
        if (status.State != GatewayPaymentState.Paid || status.TransactionId is null)
        {
            throw new InvalidOperationException("PayU reports no captured payment for the order, so there is nothing to refund.");
        }

        return status.TransactionId;
    }

    /// <summary>Reads the settings.</summary>
    /// <returns>The settings, or <see langword="null"/> when they are missing or not valid.</returns>
    private PayUSettings? ReadSettings()
    {
        return PayUSettings.TryRead(GetConfig);
    }

    /// <summary>Reads the settings, refusing to go on without them.</summary>
    /// <returns>The settings.</returns>
    /// <exception cref="InvalidOperationException">The settings are missing or not valid.</exception>
    private PayUSettings RequireSettings()
    {
        return ReadSettings() ?? throw new InvalidOperationException(NotConfiguredMessage);
    }
}
