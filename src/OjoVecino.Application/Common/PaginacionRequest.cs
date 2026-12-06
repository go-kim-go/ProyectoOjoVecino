namespace OjoVecino.Application.Common;

public sealed record PaginacionRequest(int Pagina = 1, int TamanoPagina = 20)
{
    public int PaginaNormalizada => Pagina < 1 ? 1 : Pagina;
    public int TamanoPaginaNormalizado => TamanoPagina switch
    {
        < 1 => 20,
        > 50 => 50,
        _ => TamanoPagina
    };
}
