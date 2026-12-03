using Hostpanel.Sdk.Plugins.Store;

namespace Innovayse.Plugins.PayU.Sessions;

/// <summary>
/// What the plugin remembers between calls, in its plugin wide store: the host's return address of each open payment
/// (so the <c>/return</c> callback never builds a redirect from the request) and the PayU reference of each refund (so a
/// retried refund answers the same reference). Entries expire when the store supports it.
/// </summary>
internal sealed class PayUSessionStore
{
    /// <summary>How long a return address is kept; far longer than a payer stays on the hosted checkout.</summary>
    private static readonly TimeSpan ReturnTimeToLive = TimeSpan.FromDays(7);

    /// <summary>How long a refund reference is kept: the longest the store allows.</summary>
    private static readonly TimeSpan RefundTimeToLive = PluginStoreLimits.MaxTimeToLive;

    /// <summary>The key prefix of return addresses.</summary>
    private const string ReturnPrefix = "return:";

    /// <summary>The key prefix of refund references.</summary>
    private const string RefundPrefix = "refund:";

    /// <summary>The plugin wide store.</summary>
    private readonly IPluginStore _store;

    /// <summary>Initializes a new instance of the <see cref="PayUSessionStore"/> class.</summary>
    /// <param name="store">The plugin wide store the host gives the plugin.</param>
    public PayUSessionStore(IPluginStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Remembers the host's return address of a payment.</summary>
    /// <param name="transactionId">The txnid.</param>
    /// <param name="returnUrl">The host's return address.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the address is stored.</returns>
    public Task SaveReturnAsync(string transactionId, string returnUrl, CancellationToken ct)
    {
        return SetAsync(ReturnPrefix + transactionId, returnUrl, ReturnTimeToLive, ct);
    }

    /// <summary>Reads the host's return address of a payment.</summary>
    /// <param name="transactionId">The txnid.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The address, or <see langword="null"/> when none is known.</returns>
    public Task<string?> GetReturnAsync(string transactionId, CancellationToken ct)
    {
        return _store.GetAsync(ReturnPrefix + transactionId, ct);
    }

    /// <summary>Remembers the PayU reference of a refund.</summary>
    /// <param name="token">The refund token.</param>
    /// <param name="reference">The PayU reference.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the reference is stored.</returns>
    public Task SaveRefundAsync(string token, string reference, CancellationToken ct)
    {
        return SetAsync(RefundPrefix + token, reference, RefundTimeToLive, ct);
    }

    /// <summary>Reads the PayU reference of a refund sent before.</summary>
    /// <param name="token">The refund token.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>The reference, or <see langword="null"/> when none is known.</returns>
    public Task<string?> GetRefundAsync(string token, CancellationToken ct)
    {
        return _store.GetAsync(RefundPrefix + token, ct);
    }

    /// <summary>Stores a value, with a time to live when the store supports one.</summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="timeToLive">How long to keep it.</param>
    /// <param name="ct">Cancellation token.</param>
    /// <returns>A task that completes when the value is stored.</returns>
    private Task SetAsync(string key, string value, TimeSpan timeToLive, CancellationToken ct)
    {
        return _store is IPluginStoreAdvanced advanced
            ? advanced.SetAsync(key, value, timeToLive, ct)
            : _store.SetAsync(key, value, ct);
    }
}
