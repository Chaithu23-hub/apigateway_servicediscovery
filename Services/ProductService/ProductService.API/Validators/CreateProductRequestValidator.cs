using FluentValidation;
using ProductService.API.Controllers;
using ProductService.Domain;

namespace ProductService.API.Validators;

public sealed class CreateProductRequestValidator : AbstractValidator<ProductsController.CreateProductRequest>
{
    public CreateProductRequestValidator()
    {
        RuleFor(request => request.Name).NotEmpty().MaximumLength(120);
        RuleFor(request => request.Description).MaximumLength(1000);
        RuleFor(request => request.Price)
            .GreaterThanOrEqualTo(0)
            .LessThanOrEqualTo(Product.MaximumPrice);
        RuleFor(request => request.Stock).GreaterThanOrEqualTo(0);
    }
}
