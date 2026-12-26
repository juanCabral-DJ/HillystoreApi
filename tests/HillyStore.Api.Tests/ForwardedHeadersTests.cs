using System.Net;
using System.Net.Http.Json;
using HillyStore.Application.DTOs;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

namespace HillyStore.Api.Tests;

public class ForwardedHeadersTests
{
    private const string ProxyIp = "10.0.0.5";
    private const string TrustedNetwork = "10.0.0.0/8";
    private const int AttemptsPerMinute = 10;

    // --- Flujos correctos ---

    [Fact]
    public async Task RateLimit_IsPerVisitor_BehindTrustedProxies()
    {
        using var factory = new ApiFactory();
        var client = CreateClient(factory, ProxyIp, TrustedNetwork);
        await ExhaustAsync(client, _ => "198.51.100.1, 10.0.0.9");

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "198.51.100.1, 10.0.0.9"));
        Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, "198.51.100.2, 10.0.0.9"));
    }

    // --- Errores y extremos ---

    [Fact]
    public async Task RateLimit_IgnoresAddressesInventedByTheVisitor()
    {
        using var factory = new ApiFactory();
        var client = CreateClient(factory, ProxyIp, TrustedNetwork);
        await ExhaustAsync(client, i => $"203.0.113.{i}, 198.51.100.1");

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "203.0.113.99, 198.51.100.1"));
    }

    [Theory]
    [InlineData("198.51.100.7", TrustedNetwork)] // llega directo, sin pasar por el proxy
    [InlineData(ProxyIp, null)] // sin configurar no se confía en nadie
    public async Task RateLimit_IgnoresHeader_FromUntrustedSender(string remoteIp, string? network)
    {
        using var factory = new ApiFactory();
        var client = CreateClient(factory, remoteIp, network);
        await ExhaustAsync(client, i => $"203.0.113.{i}");

        Assert.Equal(HttpStatusCode.TooManyRequests, await LoginAsync(client, "203.0.113.99"));
    }

    [Theory]
    [InlineData("no-es-una-red")]
    [InlineData("10.0.0.0/99")]
    public void Startup_Fails_WhenNetworkIsInvalid(string network)
    {
        using var factory = new ApiFactory();
        var ex = Assert.Throws<InvalidOperationException>(() => CreateClient(factory, ProxyIp, network));
        Assert.Contains("TrustedNetworks", ex.Message);
    }

    private static HttpClient CreateClient(ApiFactory factory, string remoteIp, string? network) =>
        factory.WithWebHostBuilder(builder =>
        {
            if (network != null)
            {
                builder.UseSetting("ForwardedHeaders:TrustedNetworks:0", network);
            }

            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new RemoteIpFilter(IPAddress.Parse(remoteIp))));
        }).CreateClient();

    private static async Task ExhaustAsync(HttpClient client, Func<int, string> forwardedFor)
    {
        for (var i = 0; i < AttemptsPerMinute; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await LoginAsync(client, forwardedFor(i)));
        }
    }

    private static async Task<HttpStatusCode> LoginAsync(HttpClient client, string forwardedFor)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/api/auth/login")
        {
            Content = JsonContent.Create(new AuthLoginRequest("nobody@example.com", "wrong"))
        };
        request.Headers.Add("X-Forwarded-For", forwardedFor);
        return (await client.SendAsync(request)).StatusCode;
    }

    // TestServer no asigna IP remota: se simula la de quien abre la conexión
    private sealed class RemoteIpFilter(IPAddress address) : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, continuePipeline) =>
            {
                context.Connection.RemoteIpAddress = address;
                return continuePipeline(context);
            });
            next(app);
        };
    }
}
