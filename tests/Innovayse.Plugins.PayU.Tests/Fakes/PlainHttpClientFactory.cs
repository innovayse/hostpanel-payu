namespace Innovayse.Plugins.PayU.Tests.Fakes;

/// <summary>Hands out one plain client, like the host's unnamed client.</summary>
internal sealed class PlainHttpClientFactory : IHttpClientFactory, IDisposable
{
    /// <summary>The client every call gets.</summary>
    private readonly HttpClient _client = new();

    /// <inheritdoc />
    public HttpClient CreateClient(string name)
    {
        return _client;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _client.Dispose();
    }
}
