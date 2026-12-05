using ProductService.Domain;

namespace ProductService.UnitTests;

public sealed class ProductTests
{
    [Fact]
    public void Constructor_TrimsName_AndStoresValidValues()
    {
        var product = new Product("  Mug  ", " Ceramic ", 12.50m, 4);

        Assert.Equal("Mug", product.Name);
        Assert.Equal("Ceramic", product.Description);
        Assert.Equal(12.50m, product.Price);
        Assert.Equal(4, product.Stock);
    }

    [Theory]
    [InlineData("", "name")]
    [InlineData("Product", "price")]
    [InlineData("Product", "stock")]
    public void Constructor_RejectsInvalidBusinessValues(string name, string invalidField)
    {
        var action = () => new Product(
            name, "Description",
            invalidField == "price" ? -1 : 1,
            invalidField == "stock" ? -1 : 1);

        Assert.ThrowsAny<ArgumentException>(action);
    }

    [Fact]
    public void Constructor_RejectsPriceAboveSqlDecimalPrecision()
    {
        var action = () => new Product("Product", "Description", decimal.MaxValue, 1);

        Assert.Throws<ArgumentOutOfRangeException>(action);
    }
}
