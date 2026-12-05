using OrderService.Domain;

namespace OrderService.UnitTests;

public sealed class OrderTests
{
    [Fact]
    public void Constructor_RejectsQuantityOutsideBusinessLimit()
    {
        var action = () => new Order(Guid.NewGuid(), Guid.NewGuid(), 0, 9.99m);

        Assert.Throws<ArgumentOutOfRangeException>(action);
    }
}
