using ProductService.Domain;

namespace ProductService.Application;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> GetPageAsync(int page, int pageSize, CancellationToken cancellationToken);
    Task<Product?> GetByIdAsync(Guid id, CancellationToken cancellationToken);
    Task AddAsync(Product product, CancellationToken cancellationToken);
}
