using FluentValidation;
using OrderService.API.Controllers;

namespace OrderService.API.Validators;

public sealed class CreateOrderRequestValidator : AbstractValidator<OrdersController.CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(request => request.ProductId).NotEmpty();
        RuleFor(request => request.Quantity).InclusiveBetween(1, 100);
    }
}
