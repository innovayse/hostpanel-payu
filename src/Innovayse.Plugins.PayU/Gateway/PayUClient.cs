using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Http;
using Innovayse.Plugins.PayU.Configuration;
using Innovayse.Plugins.PayU.Security;

namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>
/// Calls the PayU India command API (<c>postservice</c>): signs each request with <c>sha512(key|command|var1|salt)</c>,
/// bounds the time and the size of the answer, and refuses an answer from another host than the one asked.
/// </summary>
internal sealed class PayUClient
{
    /// <summary>The longest a command may take, connection and answer together.</summary>
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    /// <summary>The largest answer read; a verify answer for one transaction is a few kilobytes.</summary>
    private const int MaxResponseBytes = 256 * 1024;

    /// <summary>The answer had a status outside 2xx.</summary>
    private const string HttpStatusMessage = "PayU answered the command with an error status.";

    /// <summary>Makes the HTTP client each call uses.</summary>
    private readonly IHttpClientFactory _httpClientFactory;

    /// <summary>The SDK helper that bounds time and size and hides transport detail.</summary>
    private readonly PluginHttp _http;

    /// <summary>Initializes a new instance of the <see cref="PayUClient"/> class.</summary>
    /// <param name="httpClientFactory">Makes the HTTP client each call uses.</param>
    /// <param name="http">The SDK helper that bounds time and size.</param>
    public PayUClient(IHttpClientFactory httpClientFactory, PluginHttp http)
    {
        ArgumentNullException.ThrowIfNull(httpClientFactory);
        ArgumentNullException.ThrowIfNull(http);
        _httpClientFactory = httpClientFactory;
        _http = http;
    }

    /// <summary>Reads one transaction with <c>verify_payment</c>.</summary>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <param name="transactionId">The txnid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The transaction, or <see langword="null"/> when PayU did not report it.</returns>
    /// <exception cref="PluginHttpException">PayU could not be reached in time.</exception>
    /// <exception cref="PayUGatewayException">PayU answered an error or a body that is not the documented JSON.</exception>
    public async Task<PayUTransaction?> VerifyAsync(
        PayUSettings settings, PayUEndpoints endpoints, string transactionId, CancellationToken ct)
    {
        var body = await SendAsync(settings, endpoints, PayUCommands.VerifyPayment, transactionId, [], ct);
        return PayUResponseParser.ReadVerify(body, transactionId);
    }

    /// <summary>Asks for a refund with <c>cancel_refund_transaction</c>.</summary>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <param name="payUId">The PayU payment id (<c>mihpayid</c>).</param>
    /// <param name="token">The merchant's unique refund token (at most 23 characters).</param>
    /// <param name="amount">The refund amount as decimal text.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="PluginHttpException">PayU could not be reached in time.</exception>
    /// <exception cref="PayUGatewayException">PayU answered an error or a body that is not the documented JSON.</exception>
    public async Task<PayURefundReply> RefundAsync(
        PayUSettings settings, PayUEndpoints endpoints, string payUId, string token, string amount, CancellationToken ct)
    {
        var extra = new List<KeyValuePair<string, string>>
        {
            new(PayUCommands.Var2Field, token),
            new(PayUCommands.Var3Field, amount),
        };
        var body = await SendAsync(settings, endpoints, PayUCommands.CancelRefundTransaction, payUId, extra, ct);
        return PayUResponseParser.ReadRefund(body);
    }

    /// <summary>Reads the progress of a refund with <c>check_action_status_txnid</c>.</summary>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <param name="requestId">The refund request id PayU answered when the refund was queued.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>Where the refund stands.</returns>
    /// <exception cref="PluginHttpException">PayU could not be reached in time.</exception>
    /// <exception cref="PayUGatewayException">PayU answered an error, no record of the request, or a body that is not the documented JSON.</exception>
    public async Task<PaymentRefundState> CheckRefundAsync(
        PayUSettings settings, PayUEndpoints endpoints, string requestId, CancellationToken ct)
    {
        var body = await SendAsync(settings, endpoints, PayUCommands.CheckActionStatus, requestId, [], ct);
        return PayUResponseParser.ReadRefundProgress(body, requestId);
    }

    /// <summary>Posts one signed command and answers the bounded body of a 2xx answer.</summary>
    /// <param name="settings">The plugin settings.</param>
    /// <param name="endpoints">The PayU addresses.</param>
    /// <param name="command">The command name.</param>
    /// <param name="firstArgument">The value of <c>var1</c>.</param>
    /// <param name="extra">Further form fields.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The response body.</returns>
    private async Task<byte[]> SendAsync(
        PayUSettings settings,
        PayUEndpoints endpoints,
        string command,
        string firstArgument,
        IReadOnlyList<KeyValuePair<string, string>> extra,
        CancellationToken ct)
    {
        var fields = new List<KeyValuePair<string, string>>
        {
            new(PayUCommands.KeyField, settings.MerchantKey),
            new(PayUCommands.CommandField, command),
            new(PayUCommands.Var1Field, firstArgument),
        };
        fields.AddRange(extra);
        fields.Add(new(PayUCommands.HashField, PayUHash.ForCommand(settings.MerchantKey, command, firstArgument, settings.Salt)));

        var client = _httpClientFactory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, endpoints.PostService)
        {
            Content = new FormUrlEncodedContent(fields),
        };
        using var response = await _http.SendAsync(client, request, RequestTimeout, ct);
        PluginHttp.EnsureFinalHost(response, endpoints.PostService);
        if (!response.IsSuccessStatusCode)
        {
            throw new PayUGatewayException(HttpStatusMessage);
        }

        return await _http.ReadBoundedAsync(response, MaxResponseBytes, RequestTimeout, ct);
    }
}
