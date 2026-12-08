using FluentValidation;

namespace OjoVecino.Application.Incidencias;

public sealed class CrearIncidenciaRequestValidator : AbstractValidator<CrearIncidenciaRequest>
{
    public CrearIncidenciaRequestValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Descripcion).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdCategoria).GreaterThan((short)0);
    }
}

public sealed class EditarIncidenciaRequestValidator : AbstractValidator<EditarIncidenciaRequest>
{
    public EditarIncidenciaRequestValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Descripcion).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdCategoria).GreaterThan((short)0);
    }
}

public sealed class CambiarEstadoIncidenciaRequestValidator : AbstractValidator<CambiarEstadoIncidenciaRequest>
{
    public CambiarEstadoIncidenciaRequestValidator()
    {
        RuleFor(x => x.IdEstado).InclusiveBetween((byte)1, (byte)4);
        RuleFor(x => x.IdComentario).GreaterThan(0).When(x => x.IdComentario.HasValue);
    }
}
