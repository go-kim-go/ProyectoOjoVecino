using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Usuarios;
using OjoVecino.Domain.Enums;
using OjoVecino.IntegrationTests.Infrastructure;
using Xunit;

namespace OjoVecino.IntegrationTests.Auth;

[Collection(DatabaseCollection.Name)]
public sealed class AuthTests
{
    private readonly SqlServerFixture _fixture;

    public AuthTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task RegistroLoginRefreshLogoutYReutilizacionFuncionan()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var sufijo = Guid.NewGuid().ToString("N")[..8];

        var registro = await client.PostAsJsonAsync("/api/v1/auth/registro", new RegistroRequest(
            "Ana",
            "Prueba",
            $"ana.{sufijo}@correo.test",
            "ClaveSegura123!",
            "8095550000"));

        Assert.Equal(HttpStatusCode.Created, registro.StatusCode);
        var registroBody = await registro.Content.ReadFromJsonAsync<RegistroResponse>();
        Assert.NotNull(registroBody);
        Assert.Equal("Ciudadano", registroBody!.Rol);

        var login = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(
            $"ana.{sufijo}@correo.test",
            "ClaveSegura123!"));

        Assert.Equal(HttpStatusCode.OK, login.StatusCode);
        var loginBody = await login.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(loginBody);
        Assert.False(string.IsNullOrWhiteSpace(loginBody!.AccessToken));
        Assert.False(string.IsNullOrWhiteSpace(loginBody.RefreshToken));

        var refresh = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(loginBody.RefreshToken));
        Assert.Equal(HttpStatusCode.OK, refresh.StatusCode);
        var refreshBody = await refresh.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(refreshBody);
        Assert.NotEqual(loginBody.RefreshToken, refreshBody!.RefreshToken);

        var reuso = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(loginBody.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, reuso.StatusCode);

        var refreshNuevo = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(refreshBody.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshNuevo.StatusCode);

        var login2 = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(
            $"ana.{sufijo}@correo.test",
            "ClaveSegura123!"));
        var login2Body = await login2.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(login2Body);

        using var logoutRequest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/auth/logout");
        logoutRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", login2Body!.AccessToken);
        logoutRequest.Content = JsonContent.Create(new LogoutRequest(login2Body.RefreshToken));
        var logout = await client.SendAsync(logoutRequest);
        var logoutBody = await logout.Content.ReadAsStringAsync();
        Assert.True(logout.StatusCode == HttpStatusCode.NoContent, $"Logout fallo: {(int)logout.StatusCode} {logoutBody} TOKEN={login2Body.AccessToken}");

        var refreshTrasLogout = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(login2Body.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshTrasLogout.StatusCode);
    }

    [Fact]
    public async Task CiudadanoRecibe403EnAdminYUsuarioInactivoNoPuedeLoguear()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var sufijo = Guid.NewGuid().ToString("N")[..8];

        var emailCiudadano = $"ciudadano.{sufijo}@correo.test";
        var emailAdmin = $"admin.{sufijo}@correo.test";

        await RegistrarAsync(client, "Carlos", "Ciudadano", emailCiudadano, "ClaveSegura123!");
        var adminRegistro = await RegistrarAsync(client, "Ada", "Admin", emailAdmin, "ClaveSegura123!");

        await PromoverAAdminAsync(adminRegistro.IdUsuario);

        var loginCiudadano = await LoginAsync(client, emailCiudadano, "ClaveSegura123!");
        var loginAdmin = await LoginAsync(client, emailAdmin, "ClaveSegura123!");

        using var adminRequestComoCiudadano = new HttpRequestMessage(HttpMethod.Get, "/api/v1/admin/usuarios");
        adminRequestComoCiudadano.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginCiudadano.AccessToken);
        var respuestaCiudadano = await client.SendAsync(adminRequestComoCiudadano);
        Assert.Equal(HttpStatusCode.Forbidden, respuestaCiudadano.StatusCode);

        using var desactivarRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/usuarios/{loginCiudadano.IdUsuario}/activo");
        desactivarRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        desactivarRequest.Content = JsonContent.Create(new CambiarActivoRequest(false));
        var desactivar = await client.SendAsync(desactivarRequest);
        Assert.Equal(HttpStatusCode.NoContent, desactivar.StatusCode);

        var loginInactivo = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(emailCiudadano, "ClaveSegura123!"));
        Assert.Equal(HttpStatusCode.Unauthorized, loginInactivo.StatusCode);

        var refreshInactivo = await client.PostAsJsonAsync("/api/v1/auth/refresh", new RefreshTokenRequest(loginCiudadano.RefreshToken));
        Assert.Equal(HttpStatusCode.Unauthorized, refreshInactivo.StatusCode);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/usuarios/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginCiudadano.AccessToken);
        var me = await client.SendAsync(meRequest);
        Assert.Equal(HttpStatusCode.OK, me.StatusCode);
    }

    [Fact]
    public async Task AdminNoPuedeCambiarseSuPropioRolNiDesactivarse()
    {
        await using var factory = new ApiFactory(_fixture.ConnectionString);
        using var client = factory.CreateClient();
        var sufijo = Guid.NewGuid().ToString("N")[..8];

        var emailAdmin = $"admin2.{sufijo}@correo.test";
        var admin = await RegistrarAsync(client, "Root", "Admin", emailAdmin, "ClaveSegura123!");
        await PromoverAAdminAsync(admin.IdUsuario);
        var loginAdmin = await LoginAsync(client, emailAdmin, "ClaveSegura123!");

        using var rolRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/usuarios/{admin.IdUsuario}/rol");
        rolRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        rolRequest.Content = JsonContent.Create(new CambiarRolRequest((byte)Rol.Ciudadano));
        var rolResponse = await client.SendAsync(rolRequest);
        Assert.Equal(HttpStatusCode.Forbidden, rolResponse.StatusCode);

        using var activoRequest = new HttpRequestMessage(HttpMethod.Patch, $"/api/v1/admin/usuarios/{admin.IdUsuario}/activo");
        activoRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", loginAdmin.AccessToken);
        activoRequest.Content = JsonContent.Create(new CambiarActivoRequest(false));
        var activoResponse = await client.SendAsync(activoRequest);
        Assert.Equal(HttpStatusCode.Forbidden, activoResponse.StatusCode);
    }

    private static async Task<RegistroResponse> RegistrarAsync(HttpClient client, string nombre, string apellido, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/registro", new RegistroRequest(nombre, apellido, email, password, null));
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RegistroResponse>())!;
    }

    private static async Task<AuthResponseConUsuario> LoginAsync(HttpClient client, string email, string password)
    {
        var response = await client.PostAsJsonAsync("/api/v1/auth/login", new LoginRequest(email, password));
        var loginBodyText = await response.Content.ReadAsStringAsync();
        Assert.True(response.IsSuccessStatusCode, $"Login fallo: {(int)response.StatusCode} {loginBodyText}");
        var body = await response.Content.ReadFromJsonAsync<AuthResponse>();
        Assert.NotNull(body);

        using var meRequest = new HttpRequestMessage(HttpMethod.Get, "/api/v1/usuarios/me");
        meRequest.Headers.Authorization = new AuthenticationHeaderValue("Bearer", body!.AccessToken);
        var me = await client.SendAsync(meRequest);
        var meBodyText = await me.Content.ReadAsStringAsync();
        Assert.True(me.IsSuccessStatusCode, $"ME fallo: {(int)me.StatusCode} {meBodyText} TOKEN={body.AccessToken}");
        var meBody = await me.Content.ReadFromJsonAsync<UsuarioMeResponse>();
        Assert.NotNull(meBody);

        return new AuthResponseConUsuario(meBody!.IdUsuario, body.AccessToken, body.RefreshToken);
    }

    private async Task PromoverAAdminAsync(int idUsuario)
    {
        var options = new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext>()
            .UseSqlServer(_fixture.ConnectionString, sql => sql.UseNetTopologySuite())
            .Options;

        await using var db = new OjoVecino.Infrastructure.Persistence.OjoVecinoDbContext(options);
        var usuario = await db.Usuarios.SingleAsync(x => x.IdUsuario == idUsuario);
        usuario.IdRol = (byte)Rol.Administrador;
        await db.SaveChangesAsync();
    }

    private sealed record AuthResponseConUsuario(int IdUsuario, string AccessToken, string RefreshToken);
}
