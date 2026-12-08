using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Common;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Puntos;

[Collection(DatabaseCollection.Name)]
public sealed class PuntoInteresTests
{
    private readonly SqlServerFixture _fixture;
    public PuntoInteresTests(SqlServerFixture fixture) => _fixture = fixture;

    [Fact]
    public async Task Paso5_GeoYReglasFuncionan()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var emailAutor = $"autor.{sufijo}@correo.test";
        var emailOtro = $"otro.{sufijo}@correo.test";
        await RegistrarAsync(client, "Ana", "Autor", emailAutor, "ClaveSegura123!");
        await RegistrarAsync(client, "Luis", "Otro", emailOtro, "ClaveSegura123!");
        var loginAutor = await LoginAsync(client, emailAutor, "ClaveSegura123!");
        var loginOtro = await LoginAsync(client, emailOtro, "ClaveSegura123!");

        var cero = await PostAuthAsync(client, loginAutor.AccessToken, "/api/v1/puntos-interes", CrearRequest(0, 0, "Punto cero"));
        Assert.Equal(HttpStatusCode.BadRequest, cero.StatusCode);

        var crear = await PostAuthAsync(client, loginAutor.AccessToken, "/api/v1/puntos-interes",
            CrearRequest(18.4861, -69.9312, "Parque Central", 1));
        var crearBodyText = await crear.Content.ReadAsStringAsync();
        Assert.True(crear.StatusCode == HttpStatusCode.Created, crearBodyText);
        var creado = await crear.Content.ReadFromJsonAsync<PuntoInteresDetalleResponse>();
        Assert.NotNull(creado);
        Assert.Equal(18.4861, creado!.Latitud, 4);
        Assert.Equal(-69.9312, creado.Longitud, 4);

        var antes = await ContarPuntosAsync();
        var bad = await PostAuthAsync(client, loginAutor.AccessToken, "/api/v1/puntos-interes", CrearRequest(18.4870, -69.9320, "No debe existir", 999));
        Assert.Equal(HttpStatusCode.BadRequest, bad.StatusCode);
        var despues = await ContarPuntosAsync();
        Assert.Equal(antes, despues);

        var buscar = await client.PostAsJsonAsync("/api/v1/puntos-interes/buscar", new BuscarPuntosRequest(18.4862, -69.9313, 500, null, 1, 20));
        Assert.Equal(HttpStatusCode.OK, buscar.StatusCode);
        var resultado = await buscar.Content.ReadFromJsonAsync<PaginacionResponse<PuntoInteresBusquedaItemResponse>>();
        Assert.NotNull(resultado);
        var item = resultado!.Items.Single(x => x.IdPuntoInteres == creado.IdPuntoInteres);
        Assert.True(item.DistanciaMetros >= 0 && item.DistanciaMetros < 200);

        var radioMalo = await client.PostAsJsonAsync("/api/v1/puntos-interes/buscar", new BuscarPuntosRequest(18.4862, -69.9313, 999999, null, 1, 20));
        Assert.Equal(HttpStatusCode.BadRequest, radioMalo.StatusCode);

        var dupReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/puntos-interes/duplicados");
        dupReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAutor.AccessToken);
        dupReq.Content = JsonContent.Create(new DuplicadosPuntoRequest(18.48615, -69.93125));
        var dupResp = await client.SendAsync(dupReq);
        Assert.Equal(HttpStatusCode.OK, dupResp.StatusCode);
        var duplicados = await dupResp.Content.ReadFromJsonAsync<List<PuntoInteresDuplicadoResponse>>();
        Assert.Contains(duplicados!, d => d.IdPuntoInteres == creado.IdPuntoInteres);

        var detalle = await client.GetAsync($"/api/v1/puntos-interes/{creado.IdPuntoInteres}");
        Assert.Equal(HttpStatusCode.OK, detalle.StatusCode);

        var putOtro = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/puntos-interes/{creado.IdPuntoInteres}");
        putOtro.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginOtro.AccessToken);
        putOtro.Content = JsonContent.Create(new ActualizarPuntoInteresRequest("Nombre ajeno", "Desc", null));
        var putOtroResp = await client.SendAsync(putOtro);
        Assert.Equal(HttpStatusCode.Forbidden, putOtroResp.StatusCode);

        var putAutor = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/puntos-interes/{creado.IdPuntoInteres}");
        putAutor.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAutor.AccessToken);
        putAutor.Content = JsonContent.Create(new ActualizarPuntoInteresRequest("Parque Central Editado", "Descripcion editada", "Calle 1"));
        var putAutorResp = await client.SendAsync(putAutor);
        Assert.Equal(HttpStatusCode.OK, putAutorResp.StatusCode);
        var editado = await putAutorResp.Content.ReadFromJsonAsync<PuntoInteresDetalleResponse>();
        Assert.Equal("Parque Central Editado", editado!.Nombre);
        Assert.Equal(18.4861, editado.Latitud, 4);
        Assert.Equal(-69.9312, editado.Longitud, 4);
    }

    private static CrearPuntoInteresRequest CrearRequest(double lat, double lon, string nombre, short idCategoria = 1)
        => new(nombre, "Descripción de prueba", "Dirección", lat, lon,
            new CrearIncidenciaInicialRequest("Título incidencia", "Descripción incidencia", idCategoria));

    private static async Task<HttpResponseMessage> PostAuthAsync(HttpClient client, string token, string url, object body)
    {
        var req = new HttpRequestMessage(HttpMethod.Post, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Content = JsonContent.Create(body);
        return await client.SendAsync(req);
    }

    private static async Task<RegistroResponse> RegistrarAsync(HttpClient client, string nombre, string apellido, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/registro", new RegistroRequest(nombre, apellido, email, password, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegistroResponse>())!;
    }

    private static async Task<AuthResult> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        response.EnsureSuccessStatusCode();
        var body = (await response.Content.ReadFromJsonAsync<AuthResponse>())!;
        return new AuthResult(body.AccessToken);
    }

    private async Task<int> ContarPuntosAsync()
    {
        var options = new DbContextOptionsBuilder<OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext>()
            .UseSqlServer(_fixture.ConnectionString, sql => sql.UseNetTopologySuite())
            .Options;
        await using var db = new OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext(options);
        return await db.PuntosInteres.CountAsync();
    }

    private sealed record AuthResult(string AccessToken);
}
