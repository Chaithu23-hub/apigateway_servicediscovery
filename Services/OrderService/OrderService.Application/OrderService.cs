using OrderService.Domain;

namespace OrderService.Application;

public interface IOrderRepository
{
    Task AddAsync(Order order, CancellationToken cancellationToken);
    Task<IReadOnlyList<Order>> GetForCustomerAsync(Guid customerId, CancellationToken cancellationToken);
    Task<Order?> GetByIdForCustomerAsync(Guid orderId, Guid customerId, CancellationToken cancellationToken);
}

public interface IProductCatalog
{
    Task<ProductDetails?> GetProductAsync(Guid productId, CancellationToken cancellationToken);
}

public sealed record ProductDetails(Guid Id, string Name, decimal Price, int Stock);
public sealed record OrderDto(
    Guid Id, Guid ProductId, int Quantity, decimal UnitPrice, string Status, DateTime CreatedAtUtc);

public sealed class OrderService(IOrderRepository orders, IProductCatalog products)
{
    public async Task<OrderDto> CreateAsync(
        Guid customerId, Guid productId, int quantity, CancellationToken cancellationToken)
    {
        var product = await products.GetProductAsync(productId, cancellationToken)
            ?? throw new KeyNotFoundException("Product does not exist.");
        if (quantity > product.Stock)
            throw new InvalidOperationException("Requested quantity exceeds available stock.");

        var order = new Order(customerId, productId, quantity, product.Price);
        await orders.AddAsync(order, cancellationToken);
        return ToDto(order);
    }

    public async Task<IReadOnlyList<OrderDto>> GetForCustomerAsync(
        Guid customerId, CancellationToken cancellationToken)
    {
        var results = await orders.GetForCustomerAsync(customerId, cancellationToken);
        return results.Select(ToDto).ToArray();
    }

    public async Task<OrderDto?> GetByIdForCustomerAsync(
        Guid orderId, Guid customerId, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdForCustomerAsync(orderId, customerId, cancellationToken);
        return order is null ? null : ToDto(order);
    }

    private static OrderDto ToDto(Order order) =>
        new(order.Id, order.ProductId, order.Quantity, order.UnitPrice, order.Status.ToString(), order.CreatedAtUtc);
}
