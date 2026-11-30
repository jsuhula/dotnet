using FluentValidation;
using LOGICA.DTOs;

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

public class TransferRequestValidator : AbstractValidator<TransferRequestDto>
{
    public TransferRequestValidator()
    {
        RuleFor(x => x.SourceWalletId)
            .NotEmpty()
            .WithMessage("La billetera de origen (SourceWalletId) es requerida.");

        RuleFor(x => x.DestinationWalletId)
            .NotEmpty()
            .WithMessage("La billetera de destino (DestinationWalletId) es requerida.");

        RuleFor(x => x)
            .Must(x => x.SourceWalletId != x.DestinationWalletId)
            .WithMessage("No se permiten transferencias hacia la misma billetera origen.");

        RuleFor(x => x.Amount)
            .GreaterThan(0)
            .WithMessage("El monto a transferir debe ser estrictamente mayor a 0.00.");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("El concepto o descripción de la transferencia es requerido.")
            .MaximumLength(200).WithMessage("La descripción no debe exceder los 200 caracteres.");
    }
}
