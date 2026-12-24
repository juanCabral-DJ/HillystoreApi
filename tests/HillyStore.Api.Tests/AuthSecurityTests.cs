using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using HillyStore.Application.DTOs;
using HillyStore.Domain.Entities;
using HillyStore.Infrastructure.Persistence;
using HillyStore.Infrastructure.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace HillyStore.Api.Tests;

public class AuthSecurityTests
{
    private const string AdminEmail = "admin@hillystore.com";
    private const string AdminPassword = "test-admin-password";
    private const string NewPassword = "another-long-password";

    // Puerto 1: nunca hay PostgreSQL; el DbContext se reemplaza por InMemory
    private const string UnusedConnection = "Host=127.0.0.1;Port=1;Database=test;Username=test;Password=test;Timeout=1";

    private sealed class ApiFactory(
        string environment = "Production",
        string secret = "test-secret-test-secret-test-secret-0123",
        string adminPassword = AdminPassword,
        string connection = UnusedConnection) : WebApplicationFactory<Program>
    {
        private readonly string _databaseName = Guid.NewGuid().ToString();

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Jwt:Secret", secret);
            builder.UseSetting("ADMIN_DEFAULT_PASSWORD", adminPassword);
            builder.UseSetting("ConnectionStrings:DefaultConnection", connection);
            builder.ConfigureServices(services =>
            {
                services.RemoveAll<DbContextOptions<AppDbContext>>();
                services.AddDbContext<AppDbContext>(o => o.UseInMemoryDatabase(_databaseName));
            });
        }
    }

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string password, string email = AdminEmail) =>
        client.PostAsJsonAsync("/api/auth/login", new AuthLoginRequest(email, password));

    private static async Task AuthenticateAsync(HttpClient client)
    {
        var response = await LoginAsync(client, AdminPassword);
        var body = await response.Content.ReadFromJsonAsync<AuthLoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", body!.Token);
    }

    // --- Flujos correctos ---

    [Fact]
    public async Task Login_WithConfiguredPassword_GrantsAdminAccess()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await AuthenticateAsync(client);

        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/admin/products")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_ReplacesOldPassword()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(AdminPassword, NewPassword));

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, AdminPassword)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, NewPassword)).StatusCode);
    }

    // --- Errores y extremos ---

    [Theory]
    [InlineData("")]
    [InlineData("0123456789012345678901234567890")] // 31 bytes
    public void Startup_Fails_WhenJwtSecretIsMissingOrShort(string secret)
    {
        using var factory = new ApiFactory(secret: secret);
        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("Jwt:Secret", ex.Message);
    }

    [Fact]
    public void Startup_Fails_InProductionWithoutConnectionString()
    {
        using var factory = new ApiFactory(connection: "");
        var ex = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains("DefaultConnection", ex.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("short")]
    public async Task Seeder_DoesNotCreateAdmin_WhenPasswordIsMissingOrShort(string password)
    {
        using var factory = new ApiFactory(adminPassword: password);
        factory.CreateClient();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        Assert.False(await context.AdminUsers.AnyAsync());
        Assert.True(await context.Faqs.AnyAsync());
    }

    [Fact]
    public async Task AdminEndpoint_RejectsToken_SignedWithAnotherKey()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        var foreignKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(new string('x', 40)));
        var forged = new JwtService(new JwtOptions("HillyStoreApi", "HillyStoreUI", 7, foreignKey))
            .GenerateToken(new AdminUser { Id = 1, Email = AdminEmail });
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", forged.Token);

        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/admin/products")).StatusCode);
    }

    [Fact]
    public async Task Login_Returns429_AfterTenAttempts()
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, (await LoginAsync(client, "wrong", "nobody@example.com")).StatusCode);
        }

        var blocked = await LoginAsync(client, AdminPassword);

        Assert.Equal(HttpStatusCode.TooManyRequests, blocked.StatusCode);
        Assert.NotNull(blocked.Headers.RetryAfter);
        Assert.Contains("TOO_MANY_REQUESTS", await blocked.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products")).StatusCode);
    }

    [Fact]
    public async Task ChangePassword_RequiresToken()
    {
        using var factory = new ApiFactory();
        var response = await factory.CreateClient()
            .PostAsJsonAsync("/api/auth/change-password", new ChangePasswordRequest(AdminPassword, NewPassword));
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    public static TheoryData<string?, string?> InvalidPasswordChanges => new()
    {
        { "wrong-current-password", NewPassword },
        { AdminPassword, "short" },
        { AdminPassword, AdminPassword },
        { AdminPassword, new string('ñ', 37) }, // 74 bytes
        { null, null }
    };

    [Theory]
    [MemberData(nameof(InvalidPasswordChanges))]
    public async Task ChangePassword_RejectsInvalidRequests(string? current, string? replacement)
    {
        using var factory = new ApiFactory();
        var client = factory.CreateClient();
        await AuthenticateAsync(client);

        var response = await client.PostAsJsonAsync("/api/auth/change-password", new { currentPassword = current, newPassword = replacement });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await LoginAsync(client, AdminPassword)).StatusCode);
    }

    [Theory]
    [InlineData("Production", HttpStatusCode.NotFound)]
    [InlineData("Development", HttpStatusCode.OK)]
    public async Task Swagger_IsOnlyAvailableInDevelopment(string environment, HttpStatusCode expected)
    {
        using var factory = new ApiFactory(environment);
        Assert.Equal(expected, (await factory.CreateClient().GetAsync("/swagger/v1/swagger.json")).StatusCode);
    }

    [Fact]
    public void VerifyPassword_ReturnsFalse_WhenUserHasNoHash()
    {
        Assert.False(new PasswordHasher().VerifyPassword(AdminPassword, null));
    }
}
