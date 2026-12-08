using FluentValidation;

namespace OjoVecino.Application.PuntosInteres;

public static class CoordenadasReglas
{
    public static bool LatitudValida(double latitud) => latitud >= -90 && latitud <= 90;
    public static bool LongitudValida(double longitud) => longitud >= -180 && longitud <= 180;
    public static bool NoEsOrigen(double latitud, double longitud) => !(latitud == 0 && longitud == 0);
}

public sealed class BuscarPuntosRequestValidator : AbstractValidator<BuscarPuntosRequest>
{
    public BuscarPuntosRequestValidator()
    {
        RuleFor(x => x.Latitud).Must(CoordenadasReglas.LatitudValida).WithMessage("La latitud debe estar entre -90 y 90.");
        RuleFor(x => x.Longitud).Must(CoordenadasReglas.LongitudValida).WithMessage("La longitud debe estar entre -180 y 180.");
        RuleFor(x => x).Must(x => CoordenadasReglas.NoEsOrigen(x.Latitud, x.Longitud))
            .WithMessage("Las coordenadas (0, 0) no son válidas.");
        RuleFor(x => x.RadioMetros).GreaterThan(0).When(x => x.RadioMetros.HasValue)
            .WithMessage("El radio debe ser mayor a 0.");
        RuleFor(x => x.Pagina).GreaterThanOrEqualTo(1);
        RuleFor(x => x.TamanoPagina).InclusiveBetween(1, 50);
    }
}

public sealed class DuplicadosPuntoRequestValidator : AbstractValidator<DuplicadosPuntoRequest>
{
    public DuplicadosPuntoRequestValidator()
    {
        RuleFor(x => x.Latitud).Must(CoordenadasReglas.LatitudValida).WithMessage("La latitud debe estar entre -90 y 90.");
        RuleFor(x => x.Longitud).Must(CoordenadasReglas.LongitudValida).WithMessage("La longitud debe estar entre -180 y 180.");
        RuleFor(x => x).Must(x => CoordenadasReglas.NoEsOrigen(x.Latitud, x.Longitud))
            .WithMessage("Las coordenadas (0, 0) no son válidas.");
    }
}

public sealed class CrearIncidenciaInicialRequestValidator : AbstractValidator<CrearIncidenciaInicialRequest>
{
    public CrearIncidenciaInicialRequestValidator()
    {
        RuleFor(x => x.Titulo).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Descripcion).NotEmpty().MaximumLength(2000);
        RuleFor(x => x.IdCategoria).GreaterThan((short)0);
    }
}

public sealed class CrearPuntoInteresRequestValidator : AbstractValidator<CrearPuntoInteresRequest>
{
    public CrearPuntoInteresRequestValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Descripcion).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Direccion).MaximumLength(250).When(x => x.Direccion is not null);
        RuleFor(x => x.Latitud).Must(CoordenadasReglas.LatitudValida).WithMessage("La latitud debe estar entre -90 y 90.");
        RuleFor(x => x.Longitud).Must(CoordenadasReglas.LongitudValida).WithMessage("La longitud debe estar entre -180 y 180.");
        RuleFor(x => x).Must(x => CoordenadasReglas.NoEsOrigen(x.Latitud, x.Longitud))
            .WithMessage("Las coordenadas (0, 0) no son válidas.");
        RuleFor(x => x.Incidencia).NotNull().SetValidator(new CrearIncidenciaInicialRequestValidator());
    }
}

public sealed class ActualizarPuntoInteresRequestValidator : AbstractValidator<ActualizarPuntoInteresRequest>
{
    public ActualizarPuntoInteresRequestValidator()
    {
        RuleFor(x => x.Nombre).NotEmpty().MaximumLength(150);
        RuleFor(x => x.Descripcion).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.Direccion).MaximumLength(250).When(x => x.Direccion is not null);
    }
}
