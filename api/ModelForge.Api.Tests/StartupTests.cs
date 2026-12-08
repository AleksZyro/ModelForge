using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ModelForge.Api.Infrastructure;

namespace ModelForge.Api.Tests;

public sealed class StartupTests
{
    [Theory]
    [InlineData("Production", "Jwt:Secret", "change-me-with-a-very-long-secret-value")]
    [InlineData("Staging", "Jwt:Secret", "change-me-with-a-long-random-secret-for-production")]
    [InlineData("Production", "Jwt:Secret", "secret-too-short")]
    [InlineData("Staging", "Encryption:Key", " 0123456789abcdef0123456789abcdef ")]
    [InlineData("Production", "Encryption:Key", " ")]
    public void RefusesUnsafeSecretsBeforeDatabaseAccess(string environment, string setting, string value)
    {
        using var root = new WebApplicationFactory<Program>();
        using var factory = root.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.UseSetting("Jwt:Secret", Guid.NewGuid().ToString("N"));
            builder.UseSetting("Encryption:Key", Guid.NewGuid().ToString("N"));
            builder.UseSetting(setting, value);
        });

        var error = Assert.Throws<InvalidOperationException>(() => factory.CreateClient());
        Assert.Contains(setting, error.Message);
    }

    [Fact]
    public async Task DisabledDemoSeedInitializesDatabaseWithoutDemoUser()
    {
        using var root = new TestAppFactory();
        using var factory = root.WithWebHostBuilder(builder =>
            builder.UseSetting("Application:SeedDemoData", "false"));
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ModelForgeDbContext>();

        Assert.False(await db.Users.AnyAsync());
        Assert.False(await db.BenchmarkRuns.AnyAsync());
        Assert.True(await db.ApplicationSettings.AnyAsync());
    }
}
