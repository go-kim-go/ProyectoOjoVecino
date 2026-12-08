using FluentValidation;

namespace OjoVecino.Application.Categorias;

public sealed class CrearCategoriaRequestValidator : AbstractValidator<CrearCategoriaRequest>
{
    public CrearCategoriaRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(120).WithMessage("El nombre no debe exceder 120 caracteres.");
    }
}

public sealed class ActualizarCategoriaRequestValidator : AbstractValidator<ActualizarCategoriaRequest>
{
    public ActualizarCategoriaRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(120).WithMessage("El nombre no debe exceder 120 caracteres.");
    }
}
