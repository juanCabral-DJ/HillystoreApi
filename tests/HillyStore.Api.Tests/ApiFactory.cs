using System.Net.Http.Headers;
using System.Net.Http.Json;
using HillyStore.Application.DTOs;
using HillyStore.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace HillyStore.Api.Tests;

public sealed class ApiFactory(
    string environment = "Production",
    string secret = "test-secret-test-secret-test-secret-0123",
    string adminPassword = ApiFactory.AdminPassword,
    string connection = ApiFactory.UnusedConnection,
    string adminEmail = "") : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@hillystore.com";
    public const string AdminPassword = "test-admin-password";

    // Puerto 1: nunca hay PostgreSQL; el DbContext se reemplaza por InMemory
    private const string UnusedConnection = "Host=127.0.0.1;Port=1;Database=test;Username=test;Password=test;Timeout=1";

    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(environment);
        builder.UseSetting("Jwt:Secret", secret);
        builder.UseSetting("ADMIN_DEFAULT_EMAIL", adminEmail);
        builder.UseSetting("ADMIN_DEFAULT_PASSWORD", adminPassword);
        builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
        if (connection != UnusedConnection)
        {
            return;
        }

        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<AppDbContext>>();
            services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_databaseName));
        });
    }

    public static async Task AuthenticateAsync(HttpClient client)
    {
        var response = await client.PostAsJsonAsync("/api/auth/login", new AuthLoginRequest(AdminEmail, AdminPassword));
        var body = await response.Content.ReadFromJsonAsync<AuthLoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
    }
}
