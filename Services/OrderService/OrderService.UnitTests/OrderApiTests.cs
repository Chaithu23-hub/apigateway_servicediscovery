using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using OrderService.Application;
using OrderService.Infrastructure;

namespace OrderService.UnitTests;

public sealed class OrderApiTests : IClassFixture<OrderApiFactory>
{
    private readonly HttpClient _client;
    private readonly OrderApiFactory _factory;

    public OrderApiTests(OrderApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
    }

    [Fact]
    public async Task OrderEndpoints_RequireAuthentication()
    {
        using var response = await _client.GetAsync("/api/orders");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ProductServiceFailure_ReturnsServiceUnavailable()
    {
        _factory.ProductCatalog.IsAvailable = false;
        try
        {
            _client.DefaultRequestHeaders.Authorization =
                new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken());
            using var response = await _client.PostAsJsonAsync(
                "/api/orders", new { productId = Guid.NewGuid(), quantity = 1 });

            Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        }
        finally
        {
            _factory.ProductCatalog.IsAvailable = true;
        }
    }

    [Fact]
    public async Task Create_ReturnsCustomerScopedOrderLocation()
    {
        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken());
        using var response = await _client.PostAsJsonAsync(
            "/api/orders", new { productId = Guid.NewGuid(), quantity = 1 });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.NotNull(response.Headers.Location);
        var created = await response.Content.ReadFromJsonAsync<OrderDto>();
        Assert.NotNull(created);
        Assert.Equal($"/api/orders/{created.Id}", response.Headers.Location!.AbsolutePath);
        Assert.Empty(response.Headers.Location.Query);

        using var ownerResponse = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.OK, ownerResponse.StatusCode);
        var fetched = await ownerResponse.Content.ReadFromJsonAsync<OrderDto>();
        Assert.Equal(created.Id, fetched?.Id);

        _client.DefaultRequestHeaders.Authorization =
            new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _factory.CreateToken());
        using var otherCustomerResponse = await _client.GetAsync(response.Headers.Location);
        Assert.Equal(HttpStatusCode.NotFound, otherCustomerResponse.StatusCode);
    }
}

public sealed class OrderApiFactory : WebApplicationFactory<Program>
{
    private readonly string _databaseName = $"orders-{Guid.NewGuid():N}";
    private const string SigningKey = "test-signing-key-that-is-at-least-thirty-two-bytes";
    public TestProductCatalog ProductCatalog { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<DbContextOptions<OrderDbContext>>();
            services.AddDbContext<OrderDbContext>(options =>
                options.UseInMemoryDatabase(_databaseName));
            services.RemoveAll<IProductCatalog>();
            services.AddSingleton<IProductCatalog>(ProductCatalog);
        });
    }

    public string CreateToken()
    {
        var credentials = new SigningCredentials(
            new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey)),
            SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: "MicroservicesDemo",
            audience: "MicroservicesDemo",
            claims: [new Claim(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString())],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}

public sealed class TestProductCatalog : IProductCatalog
{
    public bool IsAvailable { get; set; } = true;

    public Task<ProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken) =>
        IsAvailable
            ? Task.FromResult<ProductDetails?>(new ProductDetails(productId, "Test product", 10m, 10))
            : Task.FromException<ProductDetails?>(new HttpRequestException("Product service unavailable."));
}
