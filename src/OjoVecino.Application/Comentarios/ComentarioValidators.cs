using FluentValidation;

namespace OjoVecino.Application.Comentarios;

public sealed class CrearComentarioRequestValidator : AbstractValidator<CrearComentarioRequest>
{
    public CrearComentarioRequestValidator()
    {
        RuleFor(x => x.IdTipoComentario).InclusiveBetween((byte)1, (byte)3);
        RuleFor(x => x.Contenido).NotEmpty().MaximumLength(2000);
    }
}
