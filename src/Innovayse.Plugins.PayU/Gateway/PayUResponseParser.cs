using System.Globalization;
using System.Text.Json;
using Hostpanel.Sdk.Plugins.Enums;

namespace Innovayse.Plugins.PayU.Gateway;

/// <summary>
/// Reads the JSON answers of the PayU command API. A body that is not the documented shape is a
/// <see cref="PayUGatewayException"/>, never a guess.
/// </summary>
internal static class PayUResponseParser
{
    /// <summary>The value of the top level <c>status</c> when the call succeeded.</summary>
    private const int CallSucceeded = 1;

    /// <summary>The fragment of PayU's message for a refund token used before, as documented for the refund API.</summary>
    private const string TokenAlreadyUsedMessage = "token already used";

    /// <summary>The answer is not the JSON PayU documents.</summary>
    private const string MalformedMessage = "PayU answered a body that is not the documented JSON.";

    /// <summary>
    /// Reads a <c>verify_payment</c> answer for one transaction id. Answers <see langword="null"/> when the call itself
    /// failed (<c>status</c> 0) or the answer does not hold the transaction asked for.
    /// </summary>
    /// <param name="body">The response body.</param>
    /// <param name="transactionId">The txnid that was asked for.</param>
    /// <returns>The transaction, or <see langword="null"/> when PayU did not report it.</returns>
    /// <exception cref="PayUGatewayException">The body is not the documented JSON.</exception>
    public static PayUTransaction? ReadVerify(ReadOnlySpan<byte> body, string transactionId)
    {
        using var document = Parse(body);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || ReadCallStatus(root) != CallSucceeded)
        {
            return null;
        }

        if (!root.TryGetProperty("transaction_details", out var details)
            || details.ValueKind != JsonValueKind.Object
            || !details.TryGetProperty(transactionId, out var transaction)
            || transaction.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var status = ReadText(transaction, "status");
        var answeredId = ReadText(transaction, "txnid") ?? transactionId;
        if (status is null)
        {
            return null;
        }

        return new PayUTransaction(
            answeredId,
            ReadText(transaction, "mihpayid"),
            status,
            ReadText(transaction, "unmappedstatus"),
            ReadText(transaction, "amt"));
    }

    /// <summary>Reads a <c>cancel_refund_transaction</c> answer.</summary>
    /// <param name="body">The response body.</param>
    /// <returns>The reply.</returns>
    /// <exception cref="PayUGatewayException">The body is not the documented JSON.</exception>
    public static PayURefundReply ReadRefund(ReadOnlySpan<byte> body)
    {
        using var document = Parse(body);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new PayUGatewayException(MalformedMessage);
        }

        var accepted = ReadCallStatus(root) == CallSucceeded;
        var message = ReadText(root, "msg") ?? string.Empty;
        var tokenUsed = !accepted && message.Contains(TokenAlreadyUsedMessage, StringComparison.OrdinalIgnoreCase);
        return new PayURefundReply(accepted, ReadText(root, "request_id"), tokenUsed);
    }

    /// <summary>
    /// Reads a <c>check_action_status_txnid</c> answer for one refund request. PayU documents two shapes
    /// (https://docs.payu.in/reference/check_action_status_api_with_request_id.md) and both are read strictly:
    /// the nested <c>transaction_details[request][request]</c> record with <c>status</c>, and the flat answer with
    /// <c>request_id</c> and <c>refund_status</c> at the top level. A call that failed (<c>status</c> 0, for example
    /// "Request Id not found"), a record for another request id or action, or any other body is an error, never a guess,
    /// so the refund state stays unknown and is asked again.
    /// </summary>
    /// <param name="body">The response body.</param>
    /// <param name="requestId">The refund request id that was asked for.</param>
    /// <returns>
    /// Completed for <c>success</c>, failed for <c>failure</c> or <c>failed</c> (any case), pending for every other word.
    /// </returns>
    /// <exception cref="PayUGatewayException">The body is not a documented shape or holds no record of the request.</exception>
    public static PaymentRefundState ReadRefundProgress(ReadOnlySpan<byte> body, string requestId)
    {
        using var document = Parse(body);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object || ReadCallStatus(root) != CallSucceeded)
        {
            throw new PayUGatewayException(MalformedMessage);
        }

        string? status;
        if (root.TryGetProperty("transaction_details", out var details))
        {
            status = ReadNestedRefundStatus(details, requestId);
        }
        else
        {
            // Flat shape: the request id is required and must be the one asked for.
            status = string.Equals(ReadText(root, "request_id"), requestId, StringComparison.Ordinal)
                ? ReadText(root, "refund_status")
                : null;
        }

        if (status is null)
        {
            throw new PayUGatewayException(MalformedMessage);
        }

        if (string.Equals(status, "success", StringComparison.OrdinalIgnoreCase))
        {
            return PaymentRefundState.Completed;
        }

        // A failed refund leaves the money with the merchant. Queued, in progress, processing, pending, requested, od_hit
        // and any word PayU adds later wait.
        return string.Equals(status, "failure", StringComparison.OrdinalIgnoreCase)
            || string.Equals(status, "failed", StringComparison.OrdinalIgnoreCase)
            ? PaymentRefundState.Failed
            : PaymentRefundState.Pending;
    }

    /// <summary>Reads the status of the nested <c>transaction_details[request][request]</c> record.</summary>
    /// <param name="details">The <c>transaction_details</c> member.</param>
    /// <param name="requestId">The refund request id that was asked for.</param>
    /// <returns>The status word, or <see langword="null"/> when the record is missing or belongs to something else.</returns>
    private static string? ReadNestedRefundStatus(JsonElement details, string requestId)
    {
        if (details.ValueKind != JsonValueKind.Object
            || !details.TryGetProperty(requestId, out var record)
            || record.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        if (record.TryGetProperty(requestId, out var inner) && inner.ValueKind == JsonValueKind.Object)
        {
            record = inner;
        }

        var answeredId = ReadText(record, "request_id");
        var action = ReadText(record, "action");
        if ((answeredId is not null && !string.Equals(answeredId, requestId, StringComparison.Ordinal))
            || (action is not null && !string.Equals(action, "refund", StringComparison.OrdinalIgnoreCase)))
        {
            return null;
        }

        return ReadText(record, "status");
    }

    /// <summary>Parses the body as JSON.</summary>
    /// <param name="body">The response body.</param>
    /// <returns>The document.</returns>
    /// <exception cref="PayUGatewayException">The body is not JSON.</exception>
    private static JsonDocument Parse(ReadOnlySpan<byte> body)
    {
        try
        {
            var reader = new Utf8JsonReader(body);
            return JsonDocument.ParseValue(ref reader);
        }
        catch (JsonException)
        {
            throw new PayUGatewayException(MalformedMessage);
        }
    }

    /// <summary>Reads the top level <c>status</c>, which PayU sends as a number or as text.</summary>
    /// <param name="root">The root object.</param>
    /// <returns>The status, or -1 when it is missing or not a whole number.</returns>
    private static int ReadCallStatus(JsonElement root)
    {
        if (!root.TryGetProperty("status", out var status))
        {
            return -1;
        }

        return status.ValueKind switch
        {
            JsonValueKind.Number when status.TryGetInt32(out var number) => number,
            JsonValueKind.String when int.TryParse(status.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out var number) => number,
            _ => -1,
        };
    }

    /// <summary>Reads a member as text: a string as it is, a number in its JSON form, anything else as absent.</summary>
    /// <param name="element">The object.</param>
    /// <param name="name">The member name.</param>
    /// <returns>The text, or <see langword="null"/> when the member is missing, null, empty or not a scalar.</returns>
    private static string? ReadText(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value))
        {
            return null;
        }

        var text = value.ValueKind switch
        {
            JsonValueKind.String => value.GetString(),
            JsonValueKind.Number => value.GetRawText(),
            _ => null,
        };
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
