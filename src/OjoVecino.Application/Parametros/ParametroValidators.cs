using FluentValidation;

namespace OjoVecino.Application.Parametros;

public sealed class ActualizarParametroRequestValidator : AbstractValidator<ActualizarParametroRequest>
{
    public ActualizarParametroRequestValidator()
    {
        RuleFor(x => x.Valor)
            .NotEmpty().WithMessage("El valor es obligatorio.")
            .MaximumLength(200).WithMessage("El valor no debe exceder 200 caracteres.");
    }
}
