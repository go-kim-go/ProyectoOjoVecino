namespace OjoVecino.Domain.Enums;

public enum TipoEventoHistorial : byte
{
    Creacion = 1,
    CambioEstado = 2,
    CambioPrioridad = 3,
    CambioCategoria = 4,
    Edicion = 5,
    Remocion = 6
}
