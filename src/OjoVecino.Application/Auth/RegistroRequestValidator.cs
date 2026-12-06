using FluentValidation;
using OjoVecino.Application.Common.Security;

namespace OjoVecino.Application.Auth;

public sealed class RegistroRequestValidator : AbstractValidator<RegistroRequest>
{
    public RegistroRequestValidator()
    {
        RuleFor(x => x.Nombre)
            .NotEmpty().WithMessage("El nombre es obligatorio.")
            .MaximumLength(100).WithMessage("El nombre no debe exceder 100 caracteres.");

        RuleFor(x => x.Apellido)
            .NotEmpty().WithMessage("El apellido es obligatorio.")
            .MaximumLength(100).WithMessage("El apellido no debe exceder 100 caracteres.");

        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("El correo electrónico es obligatorio.")
            .EmailAddress().WithMessage("El correo electrónico no tiene un formato válido.")
            .MaximumLength(256).WithMessage("El correo electrónico no debe exceder 256 caracteres.");

        RuleFor(x => x.Password)
            .NotEmpty().WithMessage("La contraseña es obligatoria.")
            .Must(PasswordPolicy.TieneLongitudValida)
            .WithMessage("La contraseña debe tener entre 8 y 72 bytes.")
            .Must(p => !PasswordPolicy.EsComun(p))
            .WithMessage("La contraseña es demasiado común. Elige una más segura.");

        RuleFor(x => x.Telefono)
            .MaximumLength(20).WithMessage("El teléfono no debe exceder 20 caracteres.")
            .When(x => !string.IsNullOrWhiteSpace(x.Telefono));
    }
}
