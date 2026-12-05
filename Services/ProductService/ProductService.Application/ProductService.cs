using ProductService.Domain;

namespace ProductService.Application;

public sealed record ProductDto(Guid Id, string Name, string Description, decimal Price, int Stock);

public sealed class ProductService(IProductRepository repository)
{
    public async Task<IReadOnlyList<ProductDto>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken)
    {
        if (page < 1 || pageSize is < 1 or > 100)
            throw new ArgumentOutOfRangeException(nameof(page), "Page must be positive and page size must be 1..100.");
        var offset = (long)(page - 1) * pageSize;
        if (offset > int.MaxValue)
            throw new ArgumentOutOfRangeException(nameof(page), "Requested page is outside the supported range.");
        var products = await repository.GetPageAsync(page, pageSize, cancellationToken);
        return products.Select(ToDto).ToArray();
    }

    public async Task<ProductDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdAsync(id, cancellationToken);
        return product is null ? null : ToDto(product);
    }

    public async Task<ProductDto> CreateAsync(
        string name, string description, decimal price, int stock, CancellationToken cancellationToken)
    {
        var product = new Product(name, description, price, stock);
        await repository.AddAsync(product, cancellationToken);
        return ToDto(product);
    }

    private static ProductDto ToDto(Product product) =>
        new(product.Id, product.Name, product.Description, product.Price, product.Stock);
}
