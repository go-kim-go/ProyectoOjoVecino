using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Catalogos;
using OjoVecino.Application.Categorias;
using OjoVecino.Application.Parametros;
using OjoVecino.Domain.Enums;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Catalogos;

[Collection(DatabaseCollection.Name)]
public sealed class CatalogoYParametroTests
{
    private readonly SqlServerFixture _fixture;

    public CatalogoYParametroTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task CatalogosCategoriasYParametrosFuncionan()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();

        var sufijo = Guid.NewGuid().ToString("N")[..8];
        var emailAdmin = $"admin.cat.{sufijo}@correo.test";
        var admin = await RegistrarAsync(client, "Admin", "Catalogo", emailAdmin, "ClaveSegura123!");
        await PromoverAAdminAsync(admin.IdUsuario);
        var loginAdmin = await LoginAsync(client, emailAdmin, "ClaveSegura123!");

        var catalogosResp = await client.GetAsync("/api/v1/catalogos");
        Assert.Equal(HttpStatusCode.OK, catalogosResp.StatusCode);
        var catalogos = await catalogosResp.Content.ReadFromJsonAsync<CatalogosResponse>();
        Assert.NotNull(catalogos);
        Assert.Contains(catalogos!.Estados, x => x.Nombre == "Pendiente");
        Assert.Contains(catalogos.Prioridades, x => x.Nombre == "Normal");
        Assert.Contains(catalogos.TiposComentario, x => x.Nombre == "Ciudadano");

        var crearReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/categorias");
        crearReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        crearReq.Content = JsonContent.Create(new CrearCategoriaRequest("Baches"));
        var crearResp = await client.SendAsync(crearReq);
        Assert.Equal(HttpStatusCode.Created, crearResp.StatusCode);
        var creada = await crearResp.Content.ReadFromJsonAsync<CategoriaResponse>();
        Assert.NotNull(creada);

        var dupReq = new HttpRequestMessage(HttpMethod.Post, "/api/v1/admin/categorias");
        dupReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        dupReq.Content = JsonContent.Create(new CrearCategoriaRequest("Baches"));
        var dupResp = await client.SendAsync(dupReq);
        Assert.Equal(HttpStatusCode.Conflict, dupResp.StatusCode);

        var putReq = new HttpRequestMessage(HttpMethod.Put, $"/api/v1/admin/categorias/{creada!.IdCategoria}");
        putReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        putReq.Content = JsonContent.Create(new ActualizarCategoriaRequest("Baches y hoyos", false));
        var putResp = await client.SendAsync(putReq);
        Assert.Equal(HttpStatusCode.NoContent, putResp.StatusCode);

        var listReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/categorias");
        listReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        var listResp = await client.SendAsync(listReq);
        var lista = await listResp.Content.ReadFromJsonAsync<List<CategoriaResponse>>();
        Assert.NotNull(lista);
        Assert.Contains(lista!, x => x.IdCategoria == creada.IdCategoria && x.Activo == false);

        await using var factory2 = new ApiFactory(_fixture.ConnectionString);
        using var client2 = factory2.CreateClient();
        var catalogos2 = await client2.GetFromJsonAsync<CatalogosResponse>("/api/v1/catalogos");
        Assert.NotNull(catalogos2);
        Assert.DoesNotContain(catalogos2!.Categorias, x => x.IdCategoria == creada.IdCategoria);

        using var paramsReq = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/parametros");
        paramsReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        var paramsResp = await client.SendAsync(paramsReq);
        Assert.Equal(HttpStatusCode.OK, paramsResp.StatusCode);
        var parametros = await paramsResp.Content.ReadFromJsonAsync<List<ParametroSistemaResponse>>();
        Assert.NotNull(parametros);
        Assert.Contains(parametros!, x => x.Clave == "UmbralVotosUrgente");

        var badReq = new HttpRequestMessage(HttpMethod.Put, "/api/v1/admin/parametros/UmbralVotosUrgente");
        badReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        badReq.Content = JsonContent.Create(new ActualizarParametroRequest("0"));
        var badResp = await client.SendAsync(badReq);
        Assert.Equal(HttpStatusCode.BadRequest, badResp.StatusCode);

        var okReq = new HttpRequestMessage(HttpMethod.Put, "/api/v1/admin/parametros/UmbralVotosUrgente");
        okReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        okReq.Content = JsonContent.Create(new ActualizarParametroRequest("25"));
        var okResp = await client.SendAsync(okReq);
        Assert.Equal(HttpStatusCode.NoContent, okResp.StatusCode);

        using var paramsReq2 = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/parametros");
        paramsReq2.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        var paramsResp2 = await client.SendAsync(paramsReq2);
        var parametros2 = await paramsResp2.Content.ReadFromJsonAsync<List<ParametroSistemaResponse>>();
        Assert.Equal("25", parametros2!.Single(x => x.Clave == "UmbralVotosUrgente").Valor);

        using (var scope = factory.Services.CreateScope())
        {
            var provider = scope.ServiceProvider.GetRequiredService<OjoVecino.Application.Common.Interfaces.IParametroSistemaProvider>();
            var valor = await provider.ObtenerEnteroAsync("UmbralVotosUrgente");
            Assert.Equal(25, valor);
        }

        var restoreReq = new HttpRequestMessage(HttpMethod.Put, "/api/v1/admin/parametros/UmbralVotosUrgente");
        restoreReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        restoreReq.Content = JsonContent.Create(new ActualizarParametroRequest("20"));
        var restoreResp = await client.SendAsync(restoreReq);
        Assert.Equal(HttpStatusCode.NoContent, restoreResp.StatusCode);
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
        return new AuthResult(body.AccessToken, body.RefreshToken);
    }

    private async Task PromoverAAdminAsync(int idUsuario)
    {
        var options = new DbContextOptionsBuilder<OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext>()
            .UseSqlServer(_fixture.ConnectionString, sql => sql.UseNetTopologySuite())
            .Options;
        await using var db = new OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext(options);
        var usuario = await db.Usuarios.SingleAsync(x => x.IdUsuario == idUsuario);
        usuario.IdRol = (byte)Rol.Administrador;
        await db.SaveChangesAsync();
    }

    private sealed record AuthResult(string AccessToken, string RefreshToken);
}
