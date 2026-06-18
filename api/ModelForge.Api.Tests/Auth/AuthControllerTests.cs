using System.Net;
using System.Net.Http.Json;
using ModelForge.Api.Contracts;

namespace ModelForge.Api.Tests.Auth;

public sealed class AuthControllerTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Register_Creates_User_And_Returns_Profile()
    {
        var client = factory.CreateClient(new() { HandleCookies = true });
        var email = $"user-{Guid.NewGuid():N}@example.test";

        var response = await client.PostAsJsonAsync("/api/auth/register", new RegisterRequest
        {
            Email = email,
            Password = "SafePassword123!",
            DisplayName = "Integration User"
        });

        response.EnsureSuccessStatusCode();
        var session = await response.Content.ReadFromJsonAsync<AuthSessionDto>();

        Assert.NotNull(session);
        Assert.Equal(email, session!.User.Email);
        Assert.Equal("Integration User", session.User.DisplayName);

        var meResponse = await client.GetAsync("/api/auth/me");
        meResponse.EnsureSuccessStatusCode();
    }

    [Fact]
    public async Task Login_Returns_Demo_User()
    {
        var client = await factory.CreateAuthenticatedClientAsync();

        var me = await client.GetFromJsonAsync<AuthUserDto>("/api/auth/me");

        Assert.NotNull(me);
        Assert.Equal("demo@modelforge.local", me!.Email);
        Assert.True(me.IsDemo);
    }
}
