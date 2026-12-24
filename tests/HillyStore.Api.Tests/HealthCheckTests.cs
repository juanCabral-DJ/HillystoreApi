using System.Net;
using HillyStore.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace HillyStore.Api.Tests;

public class HealthCheckTests
{
    [Theory]
    [InlineData("/health/live")]
    [InlineData("/health/ready")]
    public async Task Health_ReturnsOk_WhenDatabaseWorks(string path)
    {
        using var factory = new ApiFactory();
        Assert.Equal(HttpStatusCode.OK, (await factory.CreateClient().GetAsync(path)).StatusCode);
    }

    [Fact]
    public async Task Ready_Returns503_ButLiveStaysOk_WhenDatabaseIsUnreachable()
    {
        using var factory = new ApiFactory(connection: "Host=127.0.0.1;Port=2;Database=test;Username=test;Password=test;Timeout=1");
        var client = factory.CreateClient();

        Assert.Equal(HttpStatusCode.ServiceUnavailable, (await client.GetAsync("/health/ready")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health/live")).StatusCode);
    }

    [Fact]
    public void Model_HasNoChangesWithoutMigration()
    {
        using var context = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=unused").Options);
        Assert.False(context.Database.HasPendingModelChanges(), "El modelo cambió: crea una migración con 'dotnet ef migrations add'.");
    }
}
