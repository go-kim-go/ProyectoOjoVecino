using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Common;
using OjoVecino.Application.Incidencias;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Incidencias;

[Collection(DatabaseCollection.Name)]
public sealed class IncidenciaTests
{
    private readonly SqlServerFixture _fixture;

    public IncidenciaTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Paso6_EstadosHistorialYVisibilidadFuncionan()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var (autor, autorLogin) = await RegistrarYLoguearAsync(client, "autor6");
        var (_, otroLogin) = await RegistrarYLoguearAsync(client, "otro6");
        var adminLogin = await LoginComoAdminAsync(client);

        var punto = await CrearPuntoAsync(client, autorLogin.AccessToken, 20.63, -103.35, "Bache paso 6");

        using var crearReq = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/puntos-interes/{punto.IdPuntoInteres}/incidencias");
        crearReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        crearReq.Content = JsonContent.Create(new CrearIncidenciaRequest("Fuga de agua", "Se ve agua en la calle", 1));
        var crear = await client.SendAsync(crearReq);
        Assert.Equal(HttpStatusCode.Created, crear.StatusCode);
        var incidencia = await crear.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        Assert.NotNull(incidencia);
        Assert.Equal((byte)EstadoIncidencia.Pendiente, incidencia!.IdEstado);
        Assert.True(incidencia.EsAutor);

        using var editOtro = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{incidencia.IdIncidencia}");
        editOtro.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otroLogin.AccessToken);
        editOtro.Content = JsonContent.Create(new EditarIncidenciaRequest("Hack", "No", 1));
        var editOtroResp = await client.SendAsync(editOtro);
        Assert.Equal(HttpStatusCode.Forbidden, editOtroResp.StatusCode);

        using var editReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{incidencia.IdIncidencia}");
        editReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        editReq.Content = JsonContent.Create(new EditarIncidenciaRequest("Fuga de agua grave", "Se ve mucha agua", 2));
        var editResp = await client.SendAsync(editReq);
        Assert.Equal(HttpStatusCode.OK, editResp.StatusCode);
        var editada = await editResp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        Assert.Equal("Fuga de agua grave", editada!.Titulo);
        Assert.Equal((short)2, editada.IdCategoria);

        using var invalida = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Pendiente, null));
        var invalidaResp = await client.SendAsync(invalida);
        Assert.Equal(HttpStatusCode.Conflict, invalidaResp.StatusCode);
        var invalidaProblem = await invalidaResp.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("TRANSICION_INVALIDA", invalidaProblem!.Extensions["code"]!.ToString());

        using var t1 = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.EnProceso, null));
        var t1Resp = await client.SendAsync(t1);
        Assert.Equal(HttpStatusCode.OK, t1Resp.StatusCode);

        using var editTarde = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{incidencia.IdIncidencia}");
        editTarde.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        editTarde.Content = JsonContent.Create(new EditarIncidenciaRequest("tarde", "tarde", 1));
        var editTardeResp = await client.SendAsync(editTarde);
        Assert.Equal(HttpStatusCode.Conflict, editTardeResp.StatusCode);

        using var t2SinComentario = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Resuelta, null));
        var t2SinComentarioResp = await client.SendAsync(t2SinComentario);
        Assert.Equal(HttpStatusCode.BadRequest, t2SinComentarioResp.StatusCode);

        var (idComentarioSinEvidencia, idComentarioConEvidencia) = await SeedComentariosAsync(factory, incidencia.IdIncidencia, autor.IdUsuario);

        using var t2SinEvidencia = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Resuelta, idComentarioSinEvidencia));
        var t2SinEvidenciaResp = await client.SendAsync(t2SinEvidencia);
        Assert.Equal(HttpStatusCode.Conflict, t2SinEvidenciaResp.StatusCode);
        var sinEvidenciaProblem = await t2SinEvidenciaResp.Content.ReadFromJsonAsync<ProblemDetails>();
        Assert.Equal("COMENTARIO_SIN_EVIDENCIA", sinEvidenciaProblem!.Extensions["code"]!.ToString());

        using var t2Ok = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Resuelta, idComentarioConEvidencia));
        var t2OkResp = await client.SendAsync(t2Ok);
        Assert.Equal(HttpStatusCode.OK, t2OkResp.StatusCode);
        var resuelta = await t2OkResp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        Assert.NotNull(resuelta!.FechaResolucion);

        using var t4 = EstadoRequest(incidencia.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.EnProceso, null));
        var t4Resp = await client.SendAsync(t4);
        Assert.Equal(HttpStatusCode.OK, t4Resp.StatusCode);
        var reabierta = await t4Resp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        Assert.Equal((byte)EstadoIncidencia.EnProceso, reabierta!.IdEstado);
        Assert.Null(reabierta.FechaResolucion);

        using var crear2Req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/puntos-interes/{punto.IdPuntoInteres}/incidencias");
        crear2Req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        crear2Req.Content = JsonContent.Create(new CrearIncidenciaRequest("Otra", "desc", 1));
        var crear2Resp = await client.SendAsync(crear2Req);
        var incidencia2 = await crear2Resp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        var (_, evidencia2) = await SeedComentariosAsync(factory, incidencia2!.IdIncidencia, autor.IdUsuario);
        using var t3 = EstadoRequest(incidencia2.IdIncidencia, autorLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.Resuelta, evidencia2));
        var t3Resp = await client.SendAsync(t3);
        Assert.Equal(HttpStatusCode.OK, t3Resp.StatusCode);

        var historial = await client.GetFromJsonAsync<List<IncidenciaHistorialItemResponse>>($"/api/v1/incidencias/{incidencia.IdIncidencia}/historial");
        Assert.NotNull(historial);
        Assert.Contains(historial!, x => x.IdTipoEvento == (byte)TipoEventoHistorial.Creacion);
        Assert.Contains(historial, x => x.IdTipoEvento == (byte)TipoEventoHistorial.Edicion);
        Assert.Contains(historial, x => x.IdTipoEvento == (byte)TipoEventoHistorial.CambioCategoria);
        Assert.True(historial.Count(x => x.IdTipoEvento == (byte)TipoEventoHistorial.CambioEstado) >= 3);
        var reapertura = historial.Last(x => x.IdTipoEvento == (byte)TipoEventoHistorial.CambioEstado && x.IdEstadoNuevo == (byte)EstadoIncidencia.EnProceso);
        Assert.Equal((byte)EstadoIncidencia.Resuelta, reapertura.IdEstadoAnterior);

        await MarcarRemovidaAsync(factory, incidencia2.IdIncidencia);

        var anonDetalle = await client.GetAsync($"/api/v1/incidencias/{incidencia2.IdIncidencia}");
        Assert.Equal(HttpStatusCode.NotFound, anonDetalle.StatusCode);

        using var otroDetalleReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/incidencias/{incidencia2.IdIncidencia}");
        otroDetalleReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", otroLogin.AccessToken);
        var otroDetalle = await client.SendAsync(otroDetalleReq);
        Assert.Equal(HttpStatusCode.NotFound, otroDetalle.StatusCode);

        using var autorDetalleReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/incidencias/{incidencia2.IdIncidencia}");
        autorDetalleReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        var autorDetalle = await client.SendAsync(autorDetalleReq);
        Assert.Equal(HttpStatusCode.OK, autorDetalle.StatusCode);

        using var adminDetalleReq = new HttpRequestMessage(HttpMethod.Get, $"/api/v1/incidencias/{incidencia2.IdIncidencia}");
        adminDetalleReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminLogin.AccessToken);
        var adminDetalle = await client.SendAsync(adminDetalleReq);
        Assert.Equal(HttpStatusCode.OK, adminDetalle.StatusCode);

        using var miasReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/incidencias/mias?pagina=1&tamanoPagina=20");
        miasReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
        var miasResp = await client.SendAsync(miasReq);
        Assert.Equal(HttpStatusCode.OK, miasResp.StatusCode);
        var mias = await miasResp.Content.ReadFromJsonAsync<PaginacionResponse<IncidenciaListaItemResponse>>();
        Assert.Contains(mias!.Items, x => x.IdIncidencia == incidencia2.IdIncidencia && x.IdEstado == (byte)EstadoIncidencia.Removida);

        var (autorInactivo, autorInactivoLogin) = await RegistrarYLoguearAsync(client, "autoroff");
        var punto2 = await CrearPuntoAsync(client, autorInactivoLogin.AccessToken, 20.64, -103.36, "Punto autor off");
        using var crear3Req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/puntos-interes/{punto2.IdPuntoInteres}/incidencias");
        crear3Req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorInactivoLogin.AccessToken);
        crear3Req.Content = JsonContent.Create(new CrearIncidenciaRequest("Incidencia autor off", "desc", 1));
        var crear3Resp = await client.SendAsync(crear3Req);
        var incidencia3 = await crear3Resp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();

        await DesactivarUsuarioAsync(client, adminLogin.AccessToken, autorInactivo.IdUsuario);

        using var adminCambio = EstadoRequest(incidencia3!.IdIncidencia, adminLogin.AccessToken, new CambiarEstadoIncidenciaRequest((byte)EstadoIncidencia.EnProceso, null));
        var adminCambioResp = await client.SendAsync(adminCambio);
        Assert.Equal(HttpStatusCode.OK, adminCambioResp.StatusCode);
        var cambiadaPorAdmin = await adminCambioResp.Content.ReadFromJsonAsync<IncidenciaDetalleResponse>();
        Assert.Equal((byte)EstadoIncidencia.EnProceso, cambiadaPorAdmin!.IdEstado);

        var historial3 = await client.GetFromJsonAsync<List<IncidenciaHistorialItemResponse>>($"/api/v1/incidencias/{incidencia3.IdIncidencia}/historial");
        Assert.NotEqual(autorInactivo.IdUsuario, historial3!.Last(x => x.IdTipoEvento == (byte)TipoEventoHistorial.CambioEstado).IdUsuario);
    }

    private static HttpRequestMessage EstadoRequest(int idIncidencia, string token, CambiarEstadoIncidenciaRequest body)
    {
        var req = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/incidencias/{idIncidencia}/estado");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(body);
        return req;
    }

    private static async Task<(RegistroResponse usuario, AuthResponse login)> RegistrarYLoguearAsync(HttpClient client, string sufijo)
    {
        var correo = $"{sufijo}_{Guid.NewGuid():N}@test.local";
        const string pass = "Pass12345!";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/registro", new RegistroRequest("Nombre", "Apellido", correo, pass, null));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var usuario = await reg.Content.ReadFromJsonAsync<RegistroResponse>();
        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(correo, pass));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var tokens = await login.Content.ReadFromJsonAsync<AuthResponse>();
        return (usuario!, tokens!);
    }

    private async Task<AuthResponse> LoginComoAdminAsync(HttpClient client)
    {
        var correo = $"admin_{Guid.NewGuid():N}@test.local";
        const string pass = "Pass12345!";
        var reg = await client.PostAsJsonAsync("/api/v1/auth/registro", new RegistroRequest("Admin", "Test", correo, pass, null));
        Assert.Equal(HttpStatusCode.Created, reg.StatusCode);
        var usuario = (await reg.Content.ReadFromJsonAsync<RegistroResponse>())!;

        var options = new DbContextOptionsBuilder<OjoVecinoDbContext>()
            .UseSqlServer(_fixture.ConnectionString, sql => sql.UseNetTopologySuite())
            .Options;
        await using (var db = new OjoVecinoDbContext(options))
        {
            var entidad = await db.Usuarios.SingleAsync(x => x.IdUsuario == usuario.IdUsuario);
            entidad.IdRol = (byte)Rol.Administrador;
            await db.SaveChangesAsync();
        }

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(correo, pass));
        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        return (await login.Content.ReadFromJsonAsync<AuthResponse>())!;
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

    private static async Task<(int sinEvidencia, int conEvidencia)> SeedComentariosAsync(ApiFactory factory, int idIncidencia, int idUsuario)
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

    private static async Task DesactivarUsuarioAsync(HttpClient client, string adminToken, int idUsuario)
    {
        using var req = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/usuarios/{idUsuario}/activo");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adminToken);
        req.Content = JsonContent.Create(new { activo = false });
        var resp = await client.SendAsync(req);
        Assert.Equal(HttpStatusCode.NoContent, resp.StatusCode);
    }
}
