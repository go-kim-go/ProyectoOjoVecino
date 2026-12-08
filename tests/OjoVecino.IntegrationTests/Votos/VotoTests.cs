using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Incidencias;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.Application.Votos;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Votos;

[Collection(DatabaseCollection.Name)]
public sealed class VotoTests
{
    private readonly SqlServerFixture _fixture;

    public VotoTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Paso7_VotosYPromocionFuncionan()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var (autor, autorLogin) = await RegistrarYLoguearAsync(factory, "autor7");
        var (_, otroLogin) = await RegistrarYLoguearAsync(factory, "otro7");
        var admin = await CrearAdminAsync(factory);

        var punto = await CrearPuntoAsync(client, autorLogin.AccessToken, 20.70, -103.40, "Punto voto");
        var incidencia = await CrearIncidenciaAsync(client, autorLogin.AccessToken, punto.IdPuntoInteres, "Incidencia voto");

        // Autor no puede votar su propia incidencia
        using var votoAutorReq = VotoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, true);
        var votoAutorResp = await client.SendAsync(votoAutorReq);
        Assert.Equal(HttpStatusCode.Forbidden, votoAutorResp.StatusCode);
        var votoAutorProblem = await votoAutorResp.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("AUTOR_NO_PUEDE_VOTAR", votoAutorProblem!.Extensions["code"]!.ToString());

        // Admin (no ciudadano) no puede votar por rol
        using var votoAdminReq = VotoRequest(incidencia.IdIncidencia, admin.AccessToken, true);
        var votoAdminResp = await client.SendAsync(votoAdminReq);
        Assert.Equal(HttpStatusCode.Forbidden, votoAdminResp.StatusCode);

        // Voto válido
        using var voto1 = VotoRequest(incidencia.IdIncidencia, otroLogin.AccessToken, true);
        var voto1Resp = await client.SendAsync(voto1);
        Assert.Equal(HttpStatusCode.OK, voto1Resp.StatusCode);
        var voto1Body = await voto1Resp.Content.ReadFromJsonAsync<VotoResponse>();
        Assert.Equal(1, voto1Body!.VotosAFavor);
        Assert.Equal(0, voto1Body.VotosEnContra);
        Assert.True(voto1Body.MiVoto);

        // Mismo voto es idempotente
        using var voto1Bis = VotoRequest(incidencia.IdIncidencia, otroLogin.AccessToken, true);
        var voto1BisResp = await client.SendAsync(voto1Bis);
        Assert.Equal(HttpStatusCode.OK, voto1BisResp.StatusCode);
        var voto1BisBody = await voto1BisResp.Content.ReadFromJsonAsync<VotoResponse>();
        Assert.Equal(1, voto1BisBody!.VotosAFavor);
        Assert.Equal(0, voto1BisBody.VotosEnContra);

        // Cambiar sentido ajusta ambos contadores
        using var votoCambio = VotoRequest(incidencia.IdIncidencia, otroLogin.AccessToken, false);
        var votoCambioResp = await client.SendAsync(votoCambio);
        Assert.Equal(HttpStatusCode.OK, votoCambioResp.StatusCode);
        var votoCambioBody = await votoCambioResp.Content.ReadFromJsonAsync<VotoResponse>();
        Assert.Equal(0, votoCambioBody!.VotosAFavor);
        Assert.Equal(1, votoCambioBody.VotosEnContra);
        Assert.False(votoCambioBody.MiVoto);

        // Retirar voto
        using var retirar = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/incidencias/{incidencia.IdIncidencia}/voto");
        retirar.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otroLogin.AccessToken);
        var retirarResp = await client.SendAsync(retirar);
        Assert.Equal(HttpStatusCode.NoContent, retirarResp.StatusCode);

        // Retirar otra vez (no existe) => 204
        using var retirar2 = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/incidencias/{incidencia.IdIncidencia}/voto");
        retirar2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otroLogin.AccessToken);
        var retirar2Resp = await client.SendAsync(retirar2);
        Assert.Equal(HttpStatusCode.NoContent, retirar2Resp.StatusCode);

        // Concurrencia: 50 votos a favor de usuarios distintos => contador exacto y un solo evento CambioPrioridad
        var tokens = new List<string>();
        for (var i = 0; i < 50; i++)
        {
            var (_, login) = await RegistrarYLoguearAsync(factory, $"v{i}");
            tokens.Add(login.AccessToken);
        }

        var tareas = tokens.Select(t => Task.Run(async () =>
        {
            using var req = VotoRequest(incidencia.IdIncidencia, t, true);
            var resp = await client.SendAsync(req);
            return resp.StatusCode;
        })).ToArray();
        var resultados = await Task.WhenAll(tareas);
        Assert.All(resultados, s => Assert.Equal(HttpStatusCode.OK, s));

        var detalle = await ObtenerDetalleAsync(client, incidencia.IdIncidencia, autorLogin.AccessToken);
        Assert.Equal(50, detalle.VotosAFavor);
        Assert.Equal(0, detalle.VotosEnContra);
        Assert.Equal((byte)PrioridadIncidencia.Urgente, detalle.IdPrioridad);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var eventos = await db.IncidenciasHistorial
                .Where(x => x.IdIncidencia == incidencia.IdIncidencia && x.IdTipoEvento == (byte)TipoEventoHistorial.CambioPrioridad)
                .ToListAsync();
            Assert.Single(eventos);
            Assert.Null(eventos[0].IdUsuario);
            Assert.Equal((byte)PrioridadIncidencia.Normal, eventos[0].IdPrioridadAnterior);
            Assert.Equal((byte)PrioridadIncidencia.Urgente, eventos[0].IdPrioridadNueva);
        }

        // Retirar votos NO degrada prioridad
        using var retirarUno = new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/incidencias/{incidencia.IdIncidencia}/voto");
        retirarUno.Headers.Authorization = new AuthenticationHeaderValue("Bearer", tokens[0]);
        var retirarUnoResp = await client.SendAsync(retirarUno);
        Assert.Equal(HttpStatusCode.NoContent, retirarUnoResp.StatusCode);
        var detalleTrasRetiro = await ObtenerDetalleAsync(client, incidencia.IdIncidencia, autorLogin.AccessToken);
        Assert.Equal(49, detalleTrasRetiro.VotosAFavor);
        Assert.Equal((byte)PrioridadIncidencia.Urgente, detalleTrasRetiro.IdPrioridad);

        // Doble envío concurrente del mismo usuario => un único voto
        var (_, dobleLogin) = await RegistrarYLoguearAsync(factory, "doble");
        var antesDoble = await ObtenerDetalleAsync(client, incidencia.IdIncidencia, autorLogin.AccessToken);
        var dobleTasks = Enumerable.Range(0, 2).Select(_ => Task.Run(async () =>
        {
            using var req = VotoRequest(incidencia.IdIncidencia, dobleLogin.AccessToken, true);
            return await client.SendAsync(req);
        })).ToArray();
        var dobleResps = await Task.WhenAll(dobleTasks);
        Assert.All(dobleResps, r => Assert.Equal(HttpStatusCode.OK, r.StatusCode));

        var despuesDoble = await ObtenerDetalleAsync(client, incidencia.IdIncidencia, autorLogin.AccessToken);
        Assert.Equal(antesDoble.VotosAFavor + 1, despuesDoble.VotosAFavor);

        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var userId = GetUserIdFromToken(dobleLogin.AccessToken);
            var votosUsuario = await db.VotosIncidencia.CountAsync(x => x.IdIncidencia == incidencia.IdIncidencia && x.IdUsuario == userId);
            Assert.Equal(1, votosUsuario);
        }

        // Votar en Resuelta/Removida => 409
        var incidencia2 = await CrearIncidenciaAsync(client, autorLogin.AccessToken, punto.IdPuntoInteres, "Para resolver");
        var (idComentarioSin, idComentarioCon) = await SeedComentarioConEvidenciaAsync(factory, incidencia2.IdIncidencia, autor.IdUsuario);
        _ = idComentarioSin;
        using var resolver = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{incidencia2.IdIncidencia}/estado");
        resolver.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        resolver.Content = JsonContent.Create(new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Resuelta, idComentarioCon));
        var resolverResp = await client.SendAsync(resolver);
        Assert.Equal(HttpStatusCode.OK, resolverResp.StatusCode);

        using var votoResuelta = VotoRequest(incidencia2.IdIncidencia, otroLogin.AccessToken, true);
        var votoResueltaResp = await client.SendAsync(votoResuelta);
        Assert.Equal(HttpStatusCode.Conflict, votoResueltaResp.StatusCode);

        await MarcarRemovidaAsync(factory, incidencia2.IdIncidencia);
        using var votoRemovida = VotoRequest(incidencia2.IdIncidencia, otroLogin.AccessToken, true);
        var votoRemovidaResp = await client.SendAsync(votoRemovida);
        Assert.Equal(HttpStatusCode.Conflict, votoRemovidaResp.StatusCode);
    }

    private static HttpRequestMessage VotoRequest(int idIncidencia, string token, bool esAFavor)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{idIncidencia}/voto");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(new VotarRequest(esAFavor));
        return req;
    }

    private static async Task<IncidenciaDetalleResponse> ObtenerDetalleAsync(HttpClient client, int id, string token)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/incidencias/{id}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.OK, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>())!;
    }

    private static int GetUserIdFromToken(string accessToken)
    {
        var parts = accessToken.Split('.');
        var payload = parts[1].Replace('-', '+').Replace('_', '/');
        switch (payload.Length % 4)
        {
            case 2: payload += "=="; break;
            case 3: payload += "="; break;
        }

        var bytes = Convert.FromBase64String(payload);
        var json = System.Text.Json.JsonDocument.Parse(bytes);
        if (json.RootElement.TryGetProperty("sub", out var sub))
        {
            return int.Parse(sub.GetString()!, System.Globalization.CultureInfo.InvariantCulture);
        }

        var nameId = json.RootElement.GetProperty("http://schemas.xmlsoap.org/ws/2005/05/identity/claims/nameidentifier").GetString();
        return int.Parse(nameId!, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static async Task<(RegistroResponse usuario, AuthResponse login)> RegistrarYLoguearAsync(ApiFactory factory, string sufijo)
    {
        var correo = $"{sufijo}_{Guid.NewGuid():N}@test.local";
        const string pass = "Pass12345!";

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<OjoVecino.Application.Common.Interfaces.IPasswordHasher>();
        var jwt = scope.ServiceProvider.GetRequiredService<OjoVecino.Application.Common.Interfaces.IJwtTokenService>();

        var usuario = new Usuario
        {
            IdRol = (byte)Rol.Ciudadano,
            Nombre = "Nombre",
            Apellido = "Apellido",
            Email = correo,
            PasswordHash = hasher.Hash(pass),
            Activo = true
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var token = jwt.CrearAccessToken(usuario);
        var registro = new RegistroResponse(usuario.IdUsuario, usuario.Nombre, usuario.Apellido, usuario.Email, usuario.Telefono, Rol.Ciudadano.ToString());
        var auth = new AuthResponse(token.Token, token.ExpiraEn, "refresh-no-usado", DateTime.UtcNow.AddDays(1));
        return (registro, auth);
    }

    private static async Task<AuthResponse> CrearAdminAsync(ApiFactory factory)
    {
        var correo = $"admin_{Guid.NewGuid():N}@test.local";
        const string pass = "Pass12345!";

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<OjoVecino.Application.Common.Interfaces.IPasswordHasher>();
        var jwt = scope.ServiceProvider.GetRequiredService<OjoVecino.Application.Common.Interfaces.IJwtTokenService>();

        var usuario = new Usuario
        {
            IdRol = (byte)Rol.Administrador,
            Nombre = "Admin",
            Apellido = "Test",
            Email = correo,
            PasswordHash = hasher.Hash(pass),
            Activo = true
        };
        db.Usuarios.Add(usuario);
        await db.SaveChangesAsync();

        var token = jwt.CrearAccessToken(usuario);
        return new AuthResponse(token.Token, token.ExpiraEn, "refresh-no-usado", DateTime.UtcNow.AddDays(1));
    }



    private static async Task<PuntoInteresDetalleResponse> CrearPuntoAsync(HttpClient client, string token, double lat, double lon, string titulo)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "/api/v1/puntos-interes");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(new CrearPuntoInteresRequest(
            titulo,
            "Desc",
            "Dir",
            lat,
            lon,
            new CrearIncidenciaInicialRequest("Incidencia inicial", "Desc inicial", 1)));
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<PuntoInteresDetalleResponse>())!;
    }

    private static async Task<IncidenciaDetalleResponse> CrearIncidenciaAsync(HttpClient client, string token, int puntoId, string titulo)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/puntos-interes/{puntoId}/incidencias");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(new CrearIncidenciaRequest(titulo, "Desc", 1));
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.Created, resp.StatusCode);
        return (await resp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>())!;
    }

    private static async Task<(int sinEvidencia, int conEvidencia)> SeedComentarioConEvidenciaAsync(ApiFactory factory, int idIncidencia, int idUsuario)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();

        var c1 = new Comentario { IdIncidencia = idIncidencia, IdUsuario = idUsuario, IdTipoComentario = (byte)TipoComentario.Avance, Contenido = "sin evidencia" };
        var c2 = new Comentario { IdIncidencia = idIncidencia, IdUsuario = idUsuario, IdTipoComentario = (byte)TipoComentario.Avance, Contenido = "con evidencia" };
        db.Comentarios.AddRange(c1, c2);
        await db.SaveChangesAsync();

        db.Evidencias.Add(new Evidencia
        {
            IdComentario = c2.IdComentario,
            UrlArchivo = "https://example.com/foto.jpg",
            NombreOriginal = "foto.jpg",
            TipoMime = "image/jpeg",
            Bytes = 1234,
            HashSha256 = "0123456789abcdef0123456789abcdef"
        });
        await db.SaveChangesAsync();
        return (c1.IdComentario, c2.IdComentario);
    }

    private static async Task MarcarRemovidaAsync(ApiFactory factory, int idIncidencia)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var entidad = await db.Incidencias.SingleAsync(x => x.IdIncidencia == idIncidencia);
        entidad.IdEstado = (byte)EstadoIncidencia.Removida;
        entidad.FechaRemocion = DateTime.UtcNow;
        entidad.FechaResolucion = null;
        await db.SaveChangesAsync();
    }
}
