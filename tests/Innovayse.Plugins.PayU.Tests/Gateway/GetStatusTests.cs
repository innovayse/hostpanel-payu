using System.Net;
using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Tests.Fakes;

namespace Innovayse.Plugins.PayU.Tests.Gateway;

/// <summary>GetStatusAsync against a stub PayU with reply bodies shaped as the vendor documentation.</summary>
public sealed class GetStatusTests : IAsyncLifetime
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
    public async Task CapturedPayment_IsPaidWithAmountCurrencyAndPayUId()
    {
        _server.Enqueue(PayUFixture.VerifyBody("success", "captured", "1234.50"));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var status = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Paid, status.State);
        Assert.Equal(123450, status.AmountMinor);
        Assert.Equal("356", status.Currency);
        Assert.Equal("21564143078", status.TransactionId);
    }

    [Fact]
    public async Task Request_IsSignedVerifyPaymentForTheTransaction()
    {
        _server.Enqueue(PayUFixture.VerifyBody("success", "captured"));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        var request = Assert.Single(_server.Requests);
        Assert.Contains("command=verify_payment", request, StringComparison.Ordinal);
        Assert.Contains("var1=INV-1036", request, StringComparison.Ordinal);
        Assert.Contains(
            "hash=0f1521a56aecc9488723e0d8b1cd0c24125699f46df2aa0f6fe7934d8b1679abf1ba2eaced87e660eedb2293cffd68b6e18cca0985850b174d74d8a9f254b8d2",
            request,
            StringComparison.Ordinal);
        Assert.DoesNotContain(PayUFixture.Salt, request, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("failure", "failed")]
    [InlineData("failure", "userCancelled")]
    [InlineData("failure", "bounced")]
    [InlineData("failure", "dropped")]
    public async Task FailedOrCancelledPayment_IsDeclined(string status, string unmapped)
    {
        _server.Enqueue(PayUFixture.VerifyBody(status, unmapped));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Declined, result.State);
    }

    [Theory]
    [InlineData("pending", "pending")]
    [InlineData("pending", "initiated")]
    [InlineData("success", "auth")]
    public async Task UnfinishedPayment_IsPending(string status, string unmapped)
    {
        _server.Enqueue(PayUFixture.VerifyBody(status, unmapped));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    [Fact]
    public async Task UnknownTransaction_IsPending()
    {
        _server.Enqueue(PayUFixture.NotFoundBody());
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    [Fact]
    public async Task AnswerForAnotherTransaction_IsNeverPaid()
    {
        _server.Enqueue(PayUFixture.VerifyBody("success", "captured", transactionId: "OTHER-1"));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}")]
    [InlineData(HttpStatusCode.OK, "<html>maintenance</html>")]
    [InlineData(HttpStatusCode.OK, "{\"status\":0,\"msg\":\"Invalid Hash.\"}")]
    public async Task UnreachableOrUnreadablePayU_IsNeverPaid(HttpStatusCode code, string body)
    {
        _server.Enqueue(code, body);
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Null(result.TransactionId);
    }

    [Fact]
    public async Task CapturedWithUnreadableAmount_IsNeverPaid()
    {
        _server.Enqueue(PayUFixture.VerifyBody("success", "captured", "2,00"));
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
    }

    [Fact]
    public async Task MissingSettings_IsPendingWithoutCallingPayU()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore(), PayUFixture.Configuration(salt: null));

        var result = await plugin.GetStatusAsync(PayUFixture.TransactionId, CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task MalformedOrderId_IsPendingWithoutCallingPayU()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var result = await plugin.GetStatusAsync("bad|id", CancellationToken.None);

        Assert.Equal(GatewayPaymentState.Pending, result.State);
        Assert.Empty(_server.Requests);
    }
}
