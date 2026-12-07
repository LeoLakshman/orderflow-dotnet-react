using FluentValidation;
using OrderFlow.Api.DTOs;
using OrderFlow.Api.Models;

namespace OrderFlow.Api.Validators;

public class CreateOrderRequestValidator : AbstractValidator<CreateOrderRequest>
{
    public CreateOrderRequestValidator()
    {
        RuleFor(x => x.CustomerId).GreaterThan(0).WithMessage("A valid CustomerId is required.");
        RuleFor(x => x.Notes).MaximumLength(500);
        RuleFor(x => x.Items)
            .NotEmpty()
            .WithMessage("An order must contain at least one line item.");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.ProductId).GreaterThan(0).WithMessage("ProductId must be positive.");
            item.RuleFor(i => i.Quantity)
                .InclusiveBetween(1, 10000)
                .WithMessage("Quantity must be between 1 and 10,000.");
        });
    }
}

public class UpdateOrderStatusRequestValidator : AbstractValidator<UpdateOrderStatusRequest>
{
    public UpdateOrderStatusRequestValidator()
    {
        RuleFor(x => x.Status)
            .NotEmpty()
            .Must(s => Enum.TryParse<OrderStatus>(s, ignoreCase: true, out _))
            .WithMessage("Status must be one of: Pending, Processing, Fulfilled, Invoiced.");
    }
}
