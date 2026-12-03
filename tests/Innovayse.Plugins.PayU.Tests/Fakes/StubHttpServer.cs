using System.Collections.Concurrent;
using System.Net;
using System.Text;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Innovayse.Plugins.PayU.Tests.Fakes;

/// <summary>
/// A real HTTP server on the loopback address that answers queued replies in order (the last one repeats) and records
/// every request, so the plugin is tested through its real HTTP code.
/// </summary>
internal sealed class StubHttpServer : IAsyncDisposable
{
    /// <summary>The web application.</summary>
    private readonly WebApplication _app;

    /// <summary>The replies still to answer.</summary>
    private readonly ConcurrentQueue<(HttpStatusCode Status, string Body)> _replies = new();

    /// <summary>The recorded request bodies.</summary>
    private readonly ConcurrentQueue<string> _requests = new();

    /// <summary>The reply answered when the queue is empty.</summary>
    private (HttpStatusCode Status, string Body) _last = (HttpStatusCode.NotFound, string.Empty);

    /// <summary>Initializes a new instance of the <see cref="StubHttpServer"/> class.</summary>
    /// <param name="app">The started application.</param>
    /// <param name="baseAddress">The address it listens on.</param>
    private StubHttpServer(WebApplication app, Uri baseAddress)
    {
        _app = app;
        BaseAddress = baseAddress;
    }

    /// <summary>Gets the address the server listens on, with a trailing slash.</summary>
    public Uri BaseAddress { get; }

    /// <summary>Gets the bodies of the requests received, in order.</summary>
    public IReadOnlyList<string> Requests => [.. _requests];

    /// <summary>Starts a server on a free loopback port.</summary>
    /// <returns>The server.</returns>
    public static async Task<StubHttpServer> StartAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        var app = builder.Build();

        StubHttpServer? server = null;
        app.Run(context => server is null ? Task.CompletedTask : server.ServeAsync(context));
        await app.StartAsync();

        var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()?.Addresses.First()
            ?? throw new InvalidOperationException("The stub server has no address.");
        server = new StubHttpServer(app, new Uri(address.TrimEnd('/') + "/"));
        return server;
    }

    /// <summary>Queues a 200 JSON reply.</summary>
    /// <param name="json">The body.</param>
    public void Enqueue(string json)
    {
        _replies.Enqueue((HttpStatusCode.OK, json));
    }

    /// <summary>Queues a reply.</summary>
    /// <param name="status">The status.</param>
    /// <param name="body">The body.</param>
    public void Enqueue(HttpStatusCode status, string body)
    {
        _replies.Enqueue((status, body));
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }

    /// <summary>Records a request and answers the next reply.</summary>
    /// <param name="context">The request.</param>
    /// <returns>A task that completes when the reply is written.</returns>
    private async Task ServeAsync(HttpContext context)
    {
        using var reader = new StreamReader(context.Request.Body);
        _requests.Enqueue(await reader.ReadToEndAsync());

        if (_replies.TryDequeue(out var next))
        {
            _last = next;
        }

        context.Response.StatusCode = (int)_last.Status;
        context.Response.ContentType = "application/json";
        await context.Response.Body.WriteAsync(Encoding.UTF8.GetBytes(_last.Body));
    }
}
