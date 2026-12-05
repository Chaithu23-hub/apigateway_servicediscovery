using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using UserService.Infrastructure;

namespace UserService.UnitTests;

public sealed class AuthApiTests : IClassFixture<UserApiFactory>
{
    private readonly HttpClient _client;

    public AuthApiTests(UserApiFactory factory) => _client = factory.CreateClient();

    [Fact]
    public async Task RegistrationAndLogin_ReturnBearerToken()
    {
        const string email = "Test.User@example.local";
        const string password = "Correct-Horse-Battery-1";

        using var registration = await _client.PostAsJsonAsync(
            "/api/auth/register", new { email, password });
        Assert.Equal(HttpStatusCode.Created, registration.StatusCode);

        using var duplicateRegistration = await _client.PostAsJsonAsync(
            "/api/auth/register", new { email = email.ToLowerInvariant(), password });
        Assert.Equal(HttpStatusCode.Conflict, duplicateRegistration.StatusCode);

        using var login = await _client.PostAsJsonAsync(
            "/api/auth/login", new { email = email.ToLowerInvariant(), password });
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        using var body = await JsonDocument.ParseAsync(await login.Content.ReadAsStreamAsync());
        Assert.False(string.IsNullOrWhiteSpace(body.RootElement.GetProperty("accessToken").GetString()));
    }

    [Fact]
    public async Task Registration_RejectsWeakPassword()
    {
        using var response = await _client.PostAsJsonAsync(
            "/api/auth/register", new { email = "weak@example.local", password = "short" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public sealed class UserApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"users-{Guid.NewGuid():N}";
    private const string SigningKey = "test-signing-key-that-is-at-least-thirty-two-bytes";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<UserDbContext>>();
            services.AddDbContext<UserDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }
}
