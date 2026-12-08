using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Comentarios;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.Infrastructure.Services;
using OjoVecino.IntegrationTests.Infrastructure;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;
using System.Text.Json;
using Xunit;

namespace OjoVecino.IntegrationTests.Comentarios;

[Collection(DatabaseCollection.Name)]
public sealed class ComentarioTests
{
    private readonly SqlServerFixture _fixture;

    public ComentarioTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Paso8_ComentariosYEvidencias_FlujoBasicoYValidaciones()
    {
        var storageRoot = Path.Combine(Path.GetTempPath(), "ojo-vecino-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(storageRoot);

        try
        {
            await using var factory = new ApiFactory(_fixture.ConnectionString, storageRoot);
            using var client = factory.CreateClient();

            var (_, autorLogin) = await RegistrarYLoguearAsync(factory, "autor8");
            var punto = await CrearPuntoAsync(client, autorLogin.AccessToken, 20.71, -103.41, "Punto comentario");
            var incidenciaId = await ObtenerIncidenciaInicialIdAsync(factory, punto.IdPuntoInteres);

            using (var fake = new MultipartFormDataContent())
            {
                fake.Add(new StringContent("1"), "IdTipoComentario");
                fake.Add(new StringContent("Comentario con fake"), "Contenido");
                var bytes = System.Text.Encoding.UTF8.GetBytes("esto no es una imagen");
                var file = new ByteArrayContent(bytes);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                fake.Add(file, "archivos", "falso.jpg");

                using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/incidencias/{incidenciaId}/comentarios");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
                req.Content = fake;
                var resp = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            }

            using (var many = new MultipartFormDataContent())
            {
                many.Add(new StringContent("1"), "IdTipoComentario");
                many.Add(new StringContent("Muchos archivos"), "Contenido");
                for (var i = 0; i < 6; i++)
                {
                    var img = CrearImagenPngSinExif(20 + i, 20 + i);
                    var file = new ByteArrayContent(img);
                    file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                    many.Add(file, "archivos", $"img{i}.png");
                }

                using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/incidencias/{incidenciaId}/comentarios");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
                req.Content = many;
                var resp = await client.SendAsync(req);
                Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
                var problem = await resp.Content.ReadFromJsonAsync<ProblemDetails>();
                Assert.Equal("SOLICITUD_INVALIDA", problem!.Extensions["code"]!.ToString());
            }

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
                var p = await db.ParametrosSistema.SingleAsync(x => x.Clave == "TamanoMaximoEvidenciaMB");
                p.Valor = "1";
                await db.SaveChangesAsync();
            }

            await using (var factory2 = new ApiFactory(_fixture.ConnectionString, storageRoot))
            using (var client2 = factory2.CreateClient())
            {
                using var big = new MultipartFormDataContent();
                big.Add(new StringContent("1"), "IdTipoComentario");
                big.Add(new StringContent("Archivo grande"), "Contenido");
                var grande = new byte[(1024 * 1024) + 10];
                grande[0] = 0x89; grande[1] = 0x50; grande[2] = 0x4E; grande[3] = 0x47;
                var file = new ByteArrayContent(grande);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
                big.Add(file, "archivos", "grande.png");

                using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/incidencias/{incidenciaId}/comentarios");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
                req.Content = big;
                var resp = await client2.SendAsync(req);
                Assert.Equal(HttpStatusCode.BadRequest, resp.StatusCode);
            }

            using (var scope = factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
                var p = await db.ParametrosSistema.SingleAsync(x => x.Clave == "TamanoMaximoEvidenciaMB");
                p.Valor = "5";
                await db.SaveChangesAsync();
            }

            await using var factory3 = new ApiFactory(_fixture.ConnectionString, storageRoot);
            using var client3 = factory3.CreateClient();

            var imagenConExif = CrearImagenJpegConGpsExif();
            int idEvidencia;
            using (var ok = new MultipartFormDataContent())
            {
                ok.Add(new StringContent("1"), "IdTipoComentario");
                ok.Add(new StringContent("Comentario con evidencia"), "Contenido");
                var file = new ByteArrayContent(imagenConExif);
                file.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
                ok.Add(file, "archivos", "foto.jpg");

                using var req = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/incidencias/{incidenciaId}/comentarios");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", autorLogin.AccessToken);
                req.Content = ok;
                var resp = await client3.SendAsync(req);
                var body = await resp.Content.ReadAsStringAsync();
                Assert.True(resp.StatusCode == HttpStatusCode.Created, $"Status {(int)resp.StatusCode}: {body}");
                var creado = JsonSerializer.Deserialize<ComentarioResponse>(body, JsonOpts())!;
                Assert.Single(creado.Evidencias);
                var ev = creado.Evidencias[0];
                Assert.Equal("image/jpeg", ev.TipoMime);
                Assert.True(ev.Bytes > 0);
                idEvidencia = ev.IdEvidencia;
            }

            using (var scope = factory3.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
                var evDb = await db.Evidencias.SingleAsync(x => x.IdEvidencia == idEvidencia);
                var ruta = Path.Combine(storageRoot, evDb.UrlArchivo.Replace('/', Path.DirectorySeparatorChar));
                Assert.True(File.Exists(ruta));

                var bytesGuardados = await File.ReadAllBytesAsync(ruta);
                Assert.Equal(evDb.Bytes, bytesGuardados.Length);
                var hash = Convert.ToHexString(SHA256.HashData(bytesGuardados)).ToLowerInvariant();
                Assert.Equal(evDb.HashSha256, hash);

                using var imagenGuardada = Image.Load(bytesGuardados);
                Assert.Null(imagenGuardada.Metadata.ExifProfile);
            }

            var listResp = await client3.GetAsync($"/api/v1/incidencias/{incidenciaId}/comentarios?pagina=1&tamanoPagina=10");
            Assert.Equal(HttpStatusCode.OK, listResp.StatusCode);
        }
        finally
        {
            try { if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    [Fact]
    public async Task Paso8_Compensacion_EliminaArchivosSiFallaBd()
    {
        var storageRoot = Path.Combine(Path.GetTempPath(), "ojo-vecino-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(storageRoot);

        try
        {
            await using var factory = new ApiFactory(_fixture.ConnectionString, storageRoot);
            using var client = factory.CreateClient();
            var (_, autorLogin) = await RegistrarYLoguearAsync(factory, "comp");
            var punto = await CrearPuntoAsync(client, autorLogin.AccessToken, 20.72, -103.42, "Punto comp");
            var incidenciaId = await ObtenerIncidenciaInicialIdAsync(factory, punto.IdPuntoInteres);

            using var scope = factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
            var storage = scope.ServiceProvider.GetRequiredService<IFileStorageService>();
            var parametros = new FakeParametrosProvider();
            var service = new ComentarioService(db, parametros, storage, NullLogger<ComentarioService>.Instance);

            var img = CrearImagenPngSinExif(30, 30);
            var archivos = new List<ArchivoSubido>
            {
                new("evidencia.png", "image/png", img.Length, () => new MemoryStream(img))
            };

            var ex = await Assert.ThrowsAnyAsync<Exception>(() =>
                service.CrearAsync(incidenciaId, new UsuarioActualComentario(999999999, "Ciudadano"), 1, "comentario", archivos, CancellationToken.None));

            Assert.NotNull(ex);

            var files = Directory.Exists(storageRoot)
                ? Directory.GetFiles(storageRoot, "*", SearchOption.AllDirectories)
                : Array.Empty<string>();
            Assert.Empty(files);
        }
        finally
        {
            try { if (Directory.Exists(storageRoot)) Directory.Delete(storageRoot, recursive: true); } catch { /* best effort */ }
        }
    }

    private static System.Text.Json.JsonSerializerOptions JsonOpts() => new(System.Text.Json.JsonSerializerDefaults.Web) { PropertyNameCaseInsensitive = true };

    private static byte[] CrearImagenPngSinExif(int width, int height)
    {
        using var image = new Image<Rgba32>(width, height);
        using var ms = new MemoryStream();
        image.SaveAsPng(ms);
        return ms.ToArray();
    }

    private static byte[] CrearImagenJpegConGpsExif()
    {
        using var image = new Image<Rgba32>(40, 40);
        var exif = new ExifProfile();
        exif.SetValue(ExifTag.GPSLatitudeRef, "N");
        exif.SetValue(ExifTag.GPSLatitude, new Rational[] { new(20, 1), new(30, 1), new(0, 1) });
        exif.SetValue(ExifTag.GPSLongitudeRef, "W");
        exif.SetValue(ExifTag.GPSLongitude, new Rational[] { new(103, 1), new(15, 1), new(0, 1) });
        exif.SetValue(ExifTag.Software, "TestCamera");
        image.Metadata.ExifProfile = exif;
        using var ms = new MemoryStream();
        image.SaveAsJpeg(ms);
        return ms.ToArray();
    }

    private static async Task<(RegistroResponse usuario, AuthResponse login)> RegistrarYLoguearAsync(ApiFactory factory, string sufijo)
    {
        var correo = $"{sufijo}_{Guid.NewGuid():N}@test.local";
        const string pass = "Pass12345!";

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();
        var jwt = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();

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

    private static async Task<int> ObtenerIncidenciaInicialIdAsync(ApiFactory factory, int idPuntoInteres)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        return await db.Incidencias
            .Where(x => x.IdPuntoInteres == idPuntoInteres)
            .OrderBy(x => x.IdIncidencia)
            .Select(x => x.IdIncidencia)
            .FirstAsync();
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
        var body = await resp.Content.ReadAsStringAsync();
        Assert.True(resp.StatusCode == HttpStatusCode.Created, $"Status {(int)resp.StatusCode}: {body}");
        return JsonSerializer.Deserialize<PuntoInteresDetalleResponse>(body, JsonOpts())!;
    }

    private sealed class FakeParametrosProvider : IParametroSistemaProvider
    {
        public Task<int> ObtenerEnteroAsync(string clave, CancellationToken cancellationToken = default) => Task.FromResult(clave switch
        {
            "MaxEvidenciasPorComentario" => 3,
            "TamanoMaximoEvidenciaMB" => 5,
            _ => 1
        });

        public Task<string> ObtenerStringAsync(string clave, CancellationToken cancellationToken = default) => Task.FromResult(string.Empty);

        public Task<IReadOnlyList<string>> ObtenerListaStringAsync(string clave, CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<string>>(new[] { "image/jpeg", "image/png", "image/webp" });

        public Task ValidarAlArrancarAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Invalidar(string clave) { }
        public void InvalidarTodo() { }
    }
}
