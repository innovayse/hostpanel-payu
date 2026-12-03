using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Gateway;
using Innovayse.Plugins.PayU.Tests.Fakes;

namespace Innovayse.Plugins.PayU.Tests.Gateway;

/// <summary>The queued refund of PayU: started as pending, read through <c>check_action_status_txnid</c>, and never sent for another currency.</summary>
public sealed class RefundStateTests : IAsyncLifetime
{
    private readonly PlainHttpClientFactory _factory = new();
    private StubHttpServer _server = null!;

    /// <summary>Starts the stub PayU.</summary>
    /// <returns>A task that completes when the stub listens.</returns>
    public async Task InitializeAsync()
    {
        _server = await StubHttpServer.StartAsync();
    }

    /// <summary>Stops the stub PayU.</summary>
    /// <returns>A task that completes when the stub is stopped.</returns>
    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        _factory.Dispose();
    }

    /// <summary>A refund instruction for the sample payment.</summary>
    /// <param name="refundId">The host's refund id.</param>
    /// <param name="currency">The currency the host names, or null.</param>
    /// <returns>The instruction.</returns>
    private static RefundInstruction Instruction(string refundId, string? currency = null)
    {
        return new RefundInstruction(PayUFixture.TransactionId, 200, refundId, 0) { TransactionId = "21564143078", Currency = currency };
    }

    /// <summary>The documented answer of a refund request lookup.</summary>
    /// <param name="status">The refund status word.</param>
    /// <returns>The JSON body.</returns>
    private static string ActionStatusBody(string status)
    {
        return "{ \"status\": 1, \"msg\": \"1 out of 1 Transactions Fetched Successfully\", \"transaction_details\": { \"131101929\": { \"131101929\": "
            + "{ \"mihpayid\": \"21564143078\", \"request_id\": \"131101929\", \"amt\": \"2.00\", \"action\": \"refund\", \"status\": \"" + status + "\" } } } }";
    }

    /// <summary>A started refund is pending with the PayU request id, and a repeat sends nothing again.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task StartRefund_IsPendingWithTheRequestId_AndARepeatIsNotSentAgain()
    {
        _server.Enqueue(PayUFixture.RefundQueuedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var first = await plugin.StartRefundAsync(Instruction("refund-s1"), CancellationToken.None);
        var second = await plugin.StartRefundAsync(Instruction("refund-s1"), CancellationToken.None);

        Assert.Equal(PaymentRefundState.Pending, first.State);
        Assert.Equal("131101929", first.GatewayReference);
        Assert.Equal(first, second);
        Assert.Single(_server.Requests);
    }

    /// <summary>Every PayU progress word is read into the matching state, and the request is the signed lookup.</summary>
    /// <param name="status">The PayU status word.</param>
    /// <param name="expected">The state it means.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData("success", PaymentRefundState.Completed)]
    [InlineData("SUCCESS", PaymentRefundState.Completed)]
    [InlineData("failure", PaymentRefundState.Failed)]
    [InlineData("queued", PaymentRefundState.Pending)]
    [InlineData("in progress", PaymentRefundState.Pending)]
    [InlineData("requested", PaymentRefundState.Pending)]
    [InlineData("od_hit", PaymentRefundState.Pending)]
    [InlineData("failed", PaymentRefundState.Failed)]
    public async Task RefundState_ReadsThePayUProgress(string status, PaymentRefundState expected)
    {
        _server.Enqueue(ActionStatusBody(status));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetRefundStateAsync(Instruction("refund-s2"), "131101929", CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal("131101929", result.GatewayReference);
        var request = Assert.Single(_server.Requests);
        Assert.Contains("command=check_action_status_txnid", request, StringComparison.Ordinal);
        Assert.Contains("var1=131101929", request, StringComparison.Ordinal);
    }

    /// <summary>The flat answer of PayU's OpenAPI description (<c>refund_status</c> at the top level) is read the same way.</summary>
    /// <param name="status">The PayU refund status word.</param>
    /// <param name="expected">The state it means.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData("success", PaymentRefundState.Completed)]
    [InlineData("Success", PaymentRefundState.Completed)]
    [InlineData("failed", PaymentRefundState.Failed)]
    [InlineData("FAILURE", PaymentRefundState.Failed)]
    [InlineData("pending", PaymentRefundState.Pending)]
    [InlineData("processing", PaymentRefundState.Pending)]
    public async Task RefundState_ReadsTheFlatAnswer(string status, PaymentRefundState expected)
    {
        _server.Enqueue($$"""{ "status": 1, "request_id": "131101929", "refund_status": "{{status}}", "error_code": "E000" }""");
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetRefundStateAsync(Instruction("refund-s5"), "131101929", CancellationToken.None);

        Assert.Equal(expected, result.State);
        Assert.Equal("131101929", result.GatewayReference);
    }

    /// <summary>A flat answer for another request, without a request id, or without a refund status is refused.</summary>
    /// <param name="body">The body.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData("{ \"status\": 1, \"request_id\": \"999\", \"refund_status\": \"success\" }")]
    [InlineData("{ \"status\": 1, \"refund_status\": \"success\" }")]
    [InlineData("{ \"status\": 1, \"request_id\": \"131101929\" }")]
    [InlineData("{ \"status\": 0, \"request_id\": \"131101929\", \"refund_status\": \"success\" }")]
    public async Task RefundState_ForeignOrIncompleteFlatAnswer_Throws(string body)
    {
        _server.Enqueue(body);
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<PayUGatewayException>(
            () => plugin.GetRefundStateAsync(Instruction("refund-s6"), "131101929", CancellationToken.None));
    }

    /// <summary>An unreadable, unknown or foreign record leaves the state unknown: it throws and never reports completed.</summary>
    /// <param name="code">The HTTP status.</param>
    /// <param name="body">The body.</param>
    /// <returns>A task that completes when the test is done.</returns>
    [Theory]
    [InlineData(HttpStatusCode.OK, "{ \"status\": 0, \"msg\": \"Request Id not found\" }")]
    [InlineData(HttpStatusCode.OK, "{ \"status\": 1, \"transaction_details\": { \"131101929\": \"No action status found\" } }")]
    [InlineData(HttpStatusCode.OK, "{ \"status\": 1, \"transaction_details\": { \"999\": { \"999\": { \"request_id\": \"999\", \"status\": \"success\" } } } }")]
    [InlineData(HttpStatusCode.OK, "{ \"status\": 1, \"transaction_details\": { \"131101929\": { \"131101929\": { \"request_id\": \"131101929\", \"action\": \"cancel\", \"status\": \"success\" } } } }")]
    [InlineData(HttpStatusCode.OK, "not json")]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    public async Task RefundState_UnknownRecord_Throws(HttpStatusCode code, string body)
    {
        _server.Enqueue(code, body);
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<PayUGatewayException>(
            () => plugin.GetRefundStateAsync(Instruction("refund-s3"), "131101929", CancellationToken.None));
    }

    /// <summary>A reference that is only the refund token cannot be looked up, and PayU is not asked.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task RefundState_TokenReference_ThrowsWithoutCallingPayU()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => plugin.GetRefundStateAsync(Instruction("refund-s4"), PayURefundToken.From("refund-s4"), CancellationToken.None));
        Assert.Empty(_server.Requests);
    }

    /// <summary>A refund in another currency is refused before PayU is called, by both refund entry points.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Refund_NotInRupees_IsRefusedWithoutCallingPayU()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<ArgumentException>(() => plugin.RefundAsync(Instruction("refund-s5", "840"), CancellationToken.None));
        await Assert.ThrowsAsync<ArgumentException>(() => plugin.StartRefundAsync(Instruction("refund-s5", "840"), CancellationToken.None));
        Assert.Empty(_server.Requests);
    }

    /// <summary>A refund that names the rupee goes through.</summary>
    /// <returns>A task that completes when the test is done.</returns>
    [Fact]
    public async Task Refund_NamingTheRupee_IsSent()
    {
        _server.Enqueue(PayUFixture.RefundQueuedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var reference = await plugin.RefundAsync(Instruction("refund-s6", "356"), CancellationToken.None);

        Assert.Equal("131101929", reference);
    }
}
