using System.Net;
using System.Net.Http.Json;
using OrderService.Application;

namespace OrderService.Infrastructure;

public sealed class ProductCatalogClient(HttpClient httpClient) : IProductCatalog
{
    public async Task<ProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken)
    {
        using var response = await httpClient.GetAsync($"api/products/{productId}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;
        response.EnsureSuccessStatusCode();

        var product = await response.Content.ReadFromJsonAsync<ProductResponse>(cancellationToken: cancellationToken)
            ?? throw new InvalidOperationException("Product service returned an empty response.");
        return new ProductDetails(product.Id, product.Name, product.Price, product.Stock);
    }

    private sealed record ProductResponse(Guid Id, string Name, string Description, decimal Price, int Stock);
}
