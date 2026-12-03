using Hostpanel.Sdk.Plugins.Host;

namespace Innovayse.Plugins.PayU.Tests.Fakes;

/// <summary>A host payment API that records the orders a callback asked it to read.</summary>
internal sealed class RecordingPaymentHost : IPluginHostPaymentApi
{
    /// <summary>Gets the order ids asked for, in order.</summary>
    public List<string> ReadRequests { get; } = [];

    /// <inheritdoc />
    public Task RequestOrderReadAsync(string gatewayOrderId, CancellationToken ct)
    {
        ReadRequests.Add(gatewayOrderId);
        return Task.CompletedTask;
    }

    /// <inheritdoc />
    public Task<PluginClientProfile?> GetProfileAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientService>> ListServicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<IReadOnlyList<PluginClientInvoice>> ListInvoicesAsync(CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task<PluginSshAccess> IssueSshAccessAsync(int serviceId, string label, CancellationToken ct)
    {
        throw new NotSupportedException();
    }

    /// <inheritdoc />
    public Task RevokeSshAccessAsync(int serviceId, Guid keyId, CancellationToken ct)
    {
        throw new NotSupportedException();
    }
}
