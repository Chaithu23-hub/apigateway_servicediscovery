using Microsoft.EntityFrameworkCore;
using OrderService.Application;
using OrderService.Domain;

namespace OrderService.Infrastructure;

public sealed class OrderRepository(OrderDbContext dbContext) : IOrderRepository
{
    public async Task AddAsync(Order order, CancellationToken cancellationToken)
    {
        dbContext.Orders.Add(order);
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Order>> GetForCustomerAsync(Guid customerId, CancellationToken cancellationToken) =>
        await dbContext.Orders.AsNoTracking()
            .Where(order => order.CustomerId == customerId)
            .OrderByDescending(order => order.CreatedAtUtc)
            .ToListAsync(cancellationToken);

    public Task<Order?> GetByIdForCustomerAsync(
        Guid orderId, Guid customerId, CancellationToken cancellationToken) =>
        dbContext.Orders.AsNoTracking()
            .SingleOrDefaultAsync(
                order => order.Id == orderId && order.CustomerId == customerId,
                cancellationToken);
}
