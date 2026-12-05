using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using ProductService.Infrastructure;

namespace ProductService.UnitTests;

public sealed class ProductApiTests : IClassFixture<ProductApiFactory>
{
    private readonly HttpClient _client;
    private readonly ProductApiFactory _factory;

    public ProductApiTests(ProductApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task ProductWrites_RequireAdminRole()
    {
        var request = new { name = "Desk lamp", description = "LED", price = 24.50m, stock = 12 };

        using var anonymous = await _client.PostAsJsonAsync("/api/products", request);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, anonymous.StatusCode);

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken("Customer"));
        using var customer = await _client.PostAsJsonAsync("/api/products", request);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, customer.StatusCode);

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken("Admin"));
        using var admin = await _client.PostAsJsonAsync("/api/products", request);
        Assert.Equal(System.Net.HttpStatusCode.Created, admin.StatusCode);
    }

    [Fact]
    public async Task ProductList_IsPublic()
    {
        using var response = await _client.GetAsync("/api/products");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task ProductCreate_RejectsPriceAboveSqlPrecisionAsValidationError()
    {
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken("Admin"));
        using var response = await _client.PostAsJsonAsync(
            "/api/products",
            new { name = "High value item", description = "Test", price = 10000000000000000m, stock = 1 });
        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);

        using var body = await System.Text.Json.JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync());
        Assert.True(body.RootElement.GetProperty("errors").TryGetProperty("Price", out _));
    }
}

public sealed class ProductApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"products-{Guid.NewGuid():N}";
    private const string SigningKey = "test-signing-key-that-is-at-least-thirty-two-bytes";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<ProductDbContext>>();
            services.AddDbContext<ProductDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
        });
    }

    public string CreateToken(string role)
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "MicroservicesDemo",
            audience: "MicroservicesDemo",
            claims: [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()), new Claim(ClaimTypes.Role, role)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
