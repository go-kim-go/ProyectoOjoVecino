using FluentValidation;

namespace OjoVecino.Application.Usuarios;

public sealed class CambiarRolRequestValidator : AbstractValidator<CambiarRolRequest>
{
    public CambiarRolRequestValidator()
    {
        RuleFor(x => x.IdRol)
            .InclusiveBetween((byte)1, (byte)3)
            .WithMessage("El rol indicado no es válido.");
    }
}
