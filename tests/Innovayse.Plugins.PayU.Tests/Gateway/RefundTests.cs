using System.Net;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Gateway;
using Innovayse.Plugins.PayU.Tests.Fakes;

namespace Innovayse.Plugins.PayU.Tests.Gateway;

/// <summary>RefundAsync against a stub PayU with reply bodies shaped as the vendor documentation.</summary>
public sealed class RefundTests : IAsyncLifetime
{
    private readonly PlainHttpClientFactory _factory = new();
    private StubHttpServer _server = null!;

    public async Task InitializeAsync()
    {
        _server = await StubHttpServer.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _server.DisposeAsync();
        _factory.Dispose();
    }

    [Fact]
    public async Task PartialRefund_SendsTheAmountAndTokenAndAnswersTheRequestId()
    {
        _server.Enqueue(PayUFixture.RefundQueuedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());
        var instruction = new RefundInstruction(PayUFixture.TransactionId, 50, "refund-1", 0) { TransactionId = "21564143078" };

        var reference = await plugin.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal("131101929", reference);
        var request = Assert.Single(_server.Requests);
        Assert.Contains("command=cancel_refund_transaction", request, StringComparison.Ordinal);
        Assert.Contains("var1=21564143078", request, StringComparison.Ordinal);
        Assert.Contains("var2=" + PayURefundToken.From("refund-1"), request, StringComparison.Ordinal);
        Assert.Contains("var3=0.50", request, StringComparison.Ordinal);
    }

    [Fact]
    public async Task RepeatedRefundId_AnswersTheSameReferenceWithoutASecondRefund()
    {
        _server.Enqueue(PayUFixture.RefundQueuedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());
        var instruction = new RefundInstruction(PayUFixture.TransactionId, 200, "refund-2", 0) { TransactionId = "21564143078" };

        var first = await plugin.RefundAsync(instruction, CancellationToken.None);
        var second = await plugin.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal(first, second);
        Assert.Single(_server.Requests);
    }

    [Fact]
    public async Task TokenUsedAtPayU_IsTreatedAsTheEarlierRefund()
    {
        _server.Enqueue(PayUFixture.TokenUsedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());
        var instruction = new RefundInstruction(PayUFixture.TransactionId, 200, "refund-3", 0) { TransactionId = "21564143078" };

        var reference = await plugin.RefundAsync(instruction, CancellationToken.None);

        Assert.Equal(PayURefundToken.From("refund-3"), reference);
    }

    [Fact]
    public async Task WithoutHostTransactionId_ReadsThePayUIdFirst()
    {
        _server.Enqueue(PayUFixture.VerifyBody("success", "captured"));
        _server.Enqueue(PayUFixture.RefundQueuedBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await plugin.RefundAsync(new RefundInstruction(PayUFixture.TransactionId, 200, "refund-4", 0), CancellationToken.None);

        Assert.Equal(2, _server.Requests.Count);
        Assert.Contains("var1=21564143078", _server.Requests[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RefusedRefund_Throws()
    {
        _server.Enqueue("""{ "status": 0, "msg": "Refund amount exceeds", "mihpayid": "21564143078" }""");
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());
        var instruction = new RefundInstruction(PayUFixture.TransactionId, 200, "refund-5", 0) { TransactionId = "21564143078" };

        await Assert.ThrowsAsync<PayUGatewayException>(() => plugin.RefundAsync(instruction, CancellationToken.None));
    }

    [Fact]
    public async Task ErrorStatus_Throws()
    {
        _server.Enqueue(HttpStatusCode.BadGateway, "");
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());
        var instruction = new RefundInstruction(PayUFixture.TransactionId, 200, "refund-6", 0) { TransactionId = "21564143078" };

        await Assert.ThrowsAsync<PayUGatewayException>(() => plugin.RefundAsync(instruction, CancellationToken.None));
    }

    [Fact]
    public void Token_IsStableAndWithinPayULimit()
    {
        var token = PayURefundToken.From("4f8a3c1e-7b9d-4e2a-9c6f-0123456789ab");

        Assert.Equal(PayURefundToken.MaxLength, token.Length);
        Assert.Equal(token, PayURefundToken.From("4f8a3c1e-7b9d-4e2a-9c6f-0123456789ab"));
        Assert.NotEqual(token, PayURefundToken.From("another-refund"));
    }
}
