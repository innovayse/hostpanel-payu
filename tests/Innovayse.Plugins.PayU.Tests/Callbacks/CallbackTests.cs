using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Tests.Fakes;

namespace Innovayse.Plugins.PayU.Tests.Callbacks;

/// <summary>The public callback routes: verification, repeats and forgeries.</summary>
public sealed class CallbackTests : IAsyncLifetime
{
    private readonly PlainHttpClientFactory _factory = new();
    private readonly InMemoryPluginStore _store = new();
    private readonly RecordingPaymentHost _host = new();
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

    private async Task<PayUPaymentPlugin> PluginWithOpenSessionAsync()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, _store);
        var instruction = new PaymentInstruction(PayUFixture.TransactionId, 200, PayUFixture.ReturnUrl, null, "en", PayerEmail: "payer@example.com")
        {
            CallbackBaseUrl = PayUFixture.CallbackBaseUrl,
        };
        await plugin.CreatePaymentAsync(instruction, CancellationToken.None);
        return plugin;
    }

    [Fact]
    public async Task VerifiedReturn_AsksForARead_AndRedirectsToTheStoredReturnPage()
    {
        var plugin = await PluginWithOpenSessionAsync();

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/return", PayUFixture.SignedResponse("success"), _host, _store), CancellationToken.None);

        Assert.Equal(PluginReplyKind.Redirect, reply.Kind);
        Assert.Equal(PayUFixture.ReturnUrl, reply.Location);
        Assert.Equal(new[] { PayUFixture.TransactionId }, _host.ReadRequests);
    }

    [Fact]
    public async Task Callback_NeverMarksPaidItself_ItOnlyAsksTheHostToRead()
    {
        var plugin = await PluginWithOpenSessionAsync();

        await plugin.HandleAsync(PayUFixture.Callback("/return", PayUFixture.SignedResponse("success"), _host, _store), CancellationToken.None);

        // No call to PayU: the paid decision is made later by GetStatusAsync, which the host calls.
        Assert.Empty(_server.Requests);
    }

    [Fact]
    public async Task RepeatedCallback_IsHarmless()
    {
        var plugin = await PluginWithOpenSessionAsync();
        var fields = PayUFixture.SignedResponse("success");

        var first = await plugin.HandleAsync(PayUFixture.Callback("/webhook", fields, _host, _store), CancellationToken.None);
        var second = await plugin.HandleAsync(PayUFixture.Callback("/webhook", fields, _host, _store), CancellationToken.None);

        Assert.Equal(200, first.Status);
        Assert.Equal(200, second.Status);
        Assert.Equal(new[] { PayUFixture.TransactionId, PayUFixture.TransactionId }, _host.ReadRequests);
    }

    [Fact]
    public async Task WrongSignature_IsRefused()
    {
        var plugin = await PluginWithOpenSessionAsync();

        var reply = await plugin.HandleAsync(
            PayUFixture.Callback("/return", PayUFixture.SignedResponse("success", salt: "wrongSalt"), _host, _store), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(_host.ReadRequests);
    }

    [Fact]
    public async Task AlteredStatus_IsRefused()
    {
        var plugin = await PluginWithOpenSessionAsync();
        var fields = PayUFixture.SignedResponse("failure")
            .Select(f => f.Key == "status" ? new KeyValuePair<string, string>("status", "success") : f)
            .ToList();

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/return", fields, _host, _store), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(_host.ReadRequests);
    }

    [Fact]
    public async Task WrongReference_IsRefused()
    {
        var plugin = await PluginWithOpenSessionAsync();
        var fields = PayUFixture.SignedResponse("success")
            .Select(f => f.Key == "txnid" ? new KeyValuePair<string, string>("txnid", "INV-9999") : f)
            .ToList();

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/return", fields, _host, _store), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(_host.ReadRequests);
    }

    [Fact]
    public async Task OtherMerchantKey_IsRefused()
    {
        var plugin = await PluginWithOpenSessionAsync();

        var reply = await plugin.HandleAsync(
            PayUFixture.Callback("/return", PayUFixture.SignedResponse("success", key: "otherKey"), _host, _store), CancellationToken.None);

        Assert.Equal(400, reply.Status);
        Assert.Empty(_host.ReadRequests);
    }

    [Fact]
    public async Task DuplicatedField_IsRefused()
    {
        var plugin = await PluginWithOpenSessionAsync();
        var fields = PayUFixture.SignedResponse("success");
        fields.Add(new("status", "success"));

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/return", fields, _host, _store), CancellationToken.None);

        Assert.Equal(400, reply.Status);
    }

    [Fact]
    public async Task VerifiedReturnWithoutStoredPage_GoesToTheHostHome()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, _store);

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/return", PayUFixture.SignedResponse("success"), _host, _store), CancellationToken.None);

        Assert.Equal("/", reply.Location);
    }

    [Fact]
    public async Task UnknownRoute_IsNotFound()
    {
        var plugin = await PluginWithOpenSessionAsync();

        var reply = await plugin.HandleAsync(PayUFixture.Callback("/other", PayUFixture.SignedResponse("success"), _host, _store), CancellationToken.None);

        Assert.Equal(404, reply.Status);
    }
}
