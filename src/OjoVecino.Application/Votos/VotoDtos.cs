namespace OjoVecino.Application.Votos;

public sealed record VotarRequest(bool EsAFavor);

public sealed record VotoResponse(
    int IdIncidencia,
    int VotosAFavor,
    int VotosEnContra,
    byte IdPrioridad,
    string Prioridad,
    bool? MiVoto);
