using FluentValidation;
using LOGICA.DTOs.Deposits;

namespace LOGICA.Validators;

public class DepositRequestValidator : AbstractValidator<DepositRequestDto>
{
    public DepositRequestValidator()
    {
        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("El monto del depósito debe ser estrictamente mayor a 0.00.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("La descripción del depósito es requerida.")
            .MaximumLength(200).WithMessage("La descripción no debe exceder los 200 caracteres.");
    }
}
