using Hostpanel.Sdk.Plugins.Enums;
using Hostpanel.Sdk.Plugins.Payment;
using Hostpanel.Sdk.Plugins.Store;
using Innovayse.Plugins.PayU.Tests.Fakes;

namespace Innovayse.Plugins.PayU.Tests.Checkout;

/// <summary>CreatePaymentAsync: the signed hosted checkout form.</summary>
public sealed class CreatePaymentTests : IAsyncLifetime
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

    private static PaymentInstruction Instruction(string orderNumber = PayUFixture.TransactionId, string? email = "payer@example.com")
    {
        return new PaymentInstruction(orderNumber, 200, PayUFixture.ReturnUrl, "Invoice INV-1036", "en", PayerEmail: email)
        {
            PayerName = "Guest",
            CallbackBaseUrl = PayUFixture.CallbackBaseUrl,
        };
    }

    [Fact]
    public async Task Session_IsASignedFormPostWithTheOrderNumberAsTxnid()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var session = await plugin.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(PaymentSessionKind.FormPost, session.Kind);
        Assert.Equal(PayUFixture.TransactionId, session.GatewayOrderId);
        var fields = Assert.IsAssignableFrom<IReadOnlyList<KeyValuePair<string, string>>>(session.FormPost?.Fields).ToDictionary(f => f.Key, f => f.Value);
        Assert.Equal(PayUFixture.TransactionId, fields["txnid"]);
        Assert.Equal("2.00", fields["amount"]);
        Assert.Equal(PayUFixture.CallbackBaseUrl + "/return", fields["surl"]);
        Assert.Equal(PayUFixture.CallbackBaseUrl + "/return", fields["furl"]);
        Assert.Equal(
            "532a8befb69cab612c3eb6f4e07691b0665246961658c6095527f6dda452ac92e2ed34c23bcb8f1b5d50ebc892f6fff6d9589257937b9623772db3de90e2ab17",
            fields["hash"]);
        Assert.DoesNotContain(fields.Values, v => v.Contains(PayUFixture.Salt, StringComparison.Ordinal));
    }

    [Fact]
    public async Task RetriedCreation_ReusesTheSameTxnid()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var first = await plugin.CreatePaymentAsync(Instruction(), CancellationToken.None);
        var second = await plugin.CreatePaymentAsync(Instruction(), CancellationToken.None);

        Assert.Equal(first.GatewayOrderId, second.GatewayOrderId);
    }

    [Theory]
    [InlineData("bad|id")]
    [InlineData("INV-1036\n")]
    [InlineData("this-order-number-is-far-too-long")]
    public async Task UnusableOrderNumber_IsRefused(string orderNumber)
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<ArgumentException>(() => plugin.CreatePaymentAsync(Instruction(orderNumber), CancellationToken.None));
    }

    [Fact]
    public async Task InstructionInAnotherCurrency_IsRefused_BeforeAnythingIsStored()
    {
        var store = new InMemoryPluginStore();
        var plugin = PayUFixture.Plugin(_server, _factory, store);
        var instruction = Instruction() with { Currency = "840" };

        await Assert.ThrowsAsync<ArgumentException>(() => plugin.CreatePaymentAsync(instruction, CancellationToken.None));
        Assert.Null(await store.GetAsync("return:" + instruction.OrderNumber, CancellationToken.None));
    }

    [Fact]
    public async Task InstructionNamingTheRupee_IsAccepted()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        var session = await plugin.CreatePaymentAsync(Instruction() with { Currency = "356" }, CancellationToken.None);

        Assert.NotNull(session);
    }

    [Fact]
    public async Task MissingEmail_IsRefused()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<ArgumentException>(() => plugin.CreatePaymentAsync(Instruction(email: null), CancellationToken.None));
    }

    [Fact]
    public async Task MissingCallbackBase_IsRefused()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        await Assert.ThrowsAsync<ArgumentException>(
            () => plugin.CreatePaymentAsync(Instruction() with { CallbackBaseUrl = null }, CancellationToken.None));
    }

    [Fact]
    public async Task MissingSettings_IsRefused()
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore(), PayUFixture.Configuration(key: null));

        await Assert.ThrowsAsync<InvalidOperationException>(() => plugin.CreatePaymentAsync(Instruction(), CancellationToken.None));
    }

    [Theory]
    [InlineData("356", true)]
    [InlineData("840", false)]
    [InlineData("978", false)]
    [InlineData("INR", false)]
    public void AcceptsCurrency_OnlyTheRupee(string currency, bool accepted)
    {
        var plugin = PayUFixture.Plugin(_server, _factory, new InMemoryPluginStore());

        Assert.Equal(accepted, plugin.AcceptsCurrency(currency));
    }
}
