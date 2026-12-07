using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Merchora.Tests.Live;

// A test-owned relay disrupts only the isolated API's connections, never the shared development DB.
internal sealed class TcpRelay : IAsyncDisposable
{
    private readonly TcpListener listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource stop = new();
    private readonly ConcurrentDictionary<long, (TcpClient Front, TcpClient Back)> connections = new();
    private readonly ConcurrentBag<Task> relays = [];
    private readonly Task accept;
    private readonly int targetPort;
    private int available = 1;
    private long nextId;
    public int Port => ((IPEndPoint)listener.LocalEndpoint).Port;
    public TcpRelay(int targetPort)
    {
        this.targetPort = targetPort;
        listener.Start(); accept = Accept();
    }
    public void SetAvailable(bool value)
    {
        Volatile.Write(ref available, value ? 1 : 0);
        if (!value) foreach (var pair in connections.Values) { pair.Front.Dispose(); pair.Back.Dispose(); }
    }
    private async Task Accept()
    {
        try
        {
            while (!stop.IsCancellationRequested)
            {
                var front = await listener.AcceptTcpClientAsync(stop.Token);
                relays.Add(Relay(front, Interlocked.Increment(ref nextId)));
            }
        }
        catch (Exception error) when (error is OperationCanceledException or ObjectDisposedException or SocketException) { }
    }
    private async Task Relay(TcpClient front, long id)
    {
        using (front)
        using (var back = new TcpClient())
        {
            connections[id] = (front, back);
            try
            {
                if (Volatile.Read(ref available) == 0) return;
                await back.ConnectAsync(IPAddress.Loopback, targetPort, stop.Token);
                if (Volatile.Read(ref available) == 0) return;
                var send = front.GetStream().CopyToAsync(back.GetStream(), stop.Token);
                var receive = back.GetStream().CopyToAsync(front.GetStream(), stop.Token);
                await Task.WhenAny(send, receive);
                front.Dispose(); back.Dispose();
                await Task.WhenAll(send, receive);
            }
            catch (Exception error) when (error is IOException or SocketException or OperationCanceledException or ObjectDisposedException or InvalidOperationException) { }
            finally { connections.TryRemove(id, out _); }
        }
    }
    public async ValueTask DisposeAsync()
    {
        stop.Cancel(); listener.Stop(); SetAvailable(false);
        await accept; await Task.WhenAll(relays);
        stop.Dispose();
    }
}

// HTTP-level fault injection retains normal sockets/health middleware without stopping shared Keycloak.
internal sealed class MetadataDependency : IAsyncDisposable
{
    private readonly WebApplication app;
    public string Address { get; private set; } = "";
    public string Failure { get; set; } = "";
    private MetadataDependency(WebApplication app) => this.app = app;
    public static async Task<MetadataDependency> Start()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var dependency = new MetadataDependency(app);
        app.MapGet("/.well-known/openid-configuration", () => dependency.Failure == "discovery"
            ? Microsoft.AspNetCore.Http.Results.StatusCode(503)
            : Microsoft.AspNetCore.Http.Results.Json(new { issuer = dependency.Address, jwks_uri = dependency.Address + "/certs" }));
        app.MapGet("/certs", () => dependency.Failure == "keys"
            ? Microsoft.AspNetCore.Http.Results.StatusCode(503)
            : Microsoft.AspNetCore.Http.Results.Content(HealthyIdentityHandler.PublicKeys, "application/json"));
        await app.StartAsync();
        dependency.Address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single().TrimEnd('/');
        return dependency;
    }
    public async ValueTask DisposeAsync() { await app.StopAsync(); await app.DisposeAsync(); }
}
