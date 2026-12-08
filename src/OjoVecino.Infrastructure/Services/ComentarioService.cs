using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using OjoVecino.Application.Comentarios;
using OjoVecino.Application.Common;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp.Metadata.Profiles.Exif;
using SixLabors.ImageSharp.PixelFormats;

namespace OjoVecino.Infrastructure.Services;

public sealed partial class ComentarioService : IComentarioService
{
    private const int MaxDimensionPx = 12000;
    private readonly OjoVecinoDbContext _db;
    private readonly IParametroSistemaProvider _parametros;
    private readonly IFileStorageService _storage;
    private readonly ILogger<ComentarioService> _logger;

    public ComentarioService(
        OjoVecinoDbContext db,
        IParametroSistemaProvider parametros,
        IFileStorageService storage,
        ILogger<ComentarioService> logger)
    {
        _db = db;
        _parametros = parametros;
        _storage = storage;
        _logger = logger;
    }

    public async Task<PaginacionResponse<ComentarioResponse>> ListarPorIncidenciaAsync(int idIncidencia, int pagina, int tamanoPagina, UsuarioActualComentario? usuarioActual, CancellationToken cancellationToken = default)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        if (incidencia.IdEstado == (byte)EstadoIncidencia.Removida)
        {
            var esAutor = usuarioActual is not null && usuarioActual.IdUsuario == incidencia.IdUsuarioAutor;
            var esAdmin = usuarioActual is not null && string.Equals(usuarioActual.Rol, Rol.Administrador.ToString(), StringComparison.Ordinal);
            if (!esAutor && !esAdmin)
            {
                throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
            }
        }

        var pag = new PaginacionRequest(pagina, tamanoPagina);
        var q = _db.Comentarios.AsNoTracking()
            .Where(x => x.IdIncidencia == idIncidencia)
            .OrderBy(x => x.Fecha).ThenBy(x => x.IdComentario);

        var total = await q.CountAsync(cancellationToken);
        var items = await q
            .Skip((pag.PaginaNormalizada - 1) * pag.TamanoPaginaNormalizado)
            .Take(pag.TamanoPaginaNormalizado)
            .Select(x => new
            {
                Comentario = x,
                Usuario = x.Usuario,
                Evidencias = x.Evidencias.OrderBy(e => e.IdEvidencia).ToList()
            })
            .ToListAsync(cancellationToken);

        var respuesta = items.Select(x => new ComentarioResponse(
            x.Comentario.IdComentario,
            x.Comentario.IdIncidencia,
            x.Comentario.IdUsuario,
            x.Usuario?.Nombre ?? string.Empty,
            ObtenerInicial(x.Usuario?.Apellido),
            x.Comentario.IdTipoComentario,
            ((TipoComentario)x.Comentario.IdTipoComentario).ToString(),
            x.Comentario.Contenido,
            x.Comentario.Fecha,
            x.Evidencias.Select(e => new EvidenciaResponse(
                e.IdEvidencia,
                _storage.ObtenerUrlPublica(e.UrlArchivo),
                e.NombreOriginal,
                e.TipoMime,
                e.Bytes)).ToList())).ToList();

        return new PaginacionResponse<ComentarioResponse>(respuesta, pag.PaginaNormalizada, pag.TamanoPaginaNormalizado, total, (int)Math.Ceiling(total / (double)pag.TamanoPaginaNormalizado));
    }

    public async Task<ComentarioResponse> CrearAsync(int idIncidencia, UsuarioActualComentario usuario, byte idTipoComentario, string contenido, IReadOnlyList<ArchivoSubido> archivos, CancellationToken cancellationToken = default)
    {
        var incidencia = await _db.Incidencias.AsNoTracking()
            .SingleOrDefaultAsync(x => x.IdIncidencia == idIncidencia, cancellationToken);
        if (incidencia is null)
        {
            throw ApiException.NotFound(ErrorCodes.NoEncontrado, "La incidencia no existe.");
        }

        if (incidencia.IdEstado == (byte)EstadoIncidencia.Removida)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "No se pueden agregar comentarios a una incidencia removida.");
        }

        if (incidencia.IdEstado != (byte)EstadoIncidencia.Pendiente
            && incidencia.IdEstado != (byte)EstadoIncidencia.EnProceso
            && incidencia.IdEstado != (byte)EstadoIncidencia.Resuelta)
        {
            throw ApiException.Conflict(ErrorCodes.ConflictoEstado, "La incidencia no permite comentarios en su estado actual.");
        }

        ValidarTipoPorRol(usuario.Rol, idTipoComentario);

        var maxEvidencias = await _parametros.ObtenerEnteroAsync("MaxEvidenciasPorComentario", cancellationToken);
        var maxMb = await _parametros.ObtenerEnteroAsync("TamanoMaximoEvidenciaMB", cancellationToken);
                var tiposPermitidosLista = await _parametros.ObtenerListaStringAsync("TiposMimePermitidos", cancellationToken);
        var tiposPermitidos = tiposPermitidosLista
            .Select(x => x.ToLowerInvariant())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var archivosLista = archivos ?? Array.Empty<ArchivoSubido>();
        if (archivosLista.Count > maxEvidencias)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, $"No se permiten más de {maxEvidencias} evidencias por comentario.");
        }

        var maxBytes = (long)maxMb * 1024L * 1024L;
        var preparados = new List<EvidenciaPreparada>();

        foreach (var archivo in archivosLista)
        {
            if (archivo.Longitud <= 0)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El archivo de evidencia está vacío.");
            }

            if (archivo.Longitud > maxBytes)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, $"Cada evidencia debe pesar como máximo {maxMb} MB.");
            }

            await using var original = archivo.AbrirLectura();
            await using var ms = new MemoryStream();
            await original.CopyToAsync(ms, cancellationToken);
            var bytesOriginales = ms.ToArray();
            if (bytesOriginales.LongLength > maxBytes)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, $"Cada evidencia debe pesar como máximo {maxMb} MB.");
            }

            var tipoDetectado = DetectarTipo(bytesOriginales);
            if (tipoDetectado is null || !tiposPermitidos.Contains(tipoDetectado.Mime))
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "Tipo de archivo no permitido. Solo se aceptan imágenes JPEG, PNG o WebP válidas.");
            }

            byte[] bytesLimpios;
            try
            {
                bytesLimpios = ReencodeSinMetadatos(bytesOriginales, tipoDetectado);
            }
            catch (ApiException)
            {
                throw;
            }
            catch (Exception)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "La imagen es inválida o está corrupta.");
            }

            if (bytesLimpios.LongLength > maxBytes)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, $"Cada evidencia debe pesar como máximo {maxMb} MB.");
            }

            var hash = Convert.ToHexString(SHA256.HashData(bytesLimpios)).ToLowerInvariant();
            var nombreOriginal = SanitizarNombreOriginal(archivo.NombreOriginal, tipoDetectado.Extension);
            preparados.Add(new EvidenciaPreparada(bytesLimpios, nombreOriginal, tipoDetectado.Mime, tipoDetectado.Extension, hash));
        }

        var clavesGuardadas = new List<string>();
        try
        {
            foreach (var prep in preparados)
            {
                await using var ms = new MemoryStream(prep.Bytes, writable: false);
                var guardado = await _storage.GuardarAsync(ms, prep.Extension, prep.Mime, cancellationToken);
                prep.Clave = guardado.Clave;
                clavesGuardadas.Add(guardado.Clave);
            }

                var contenidoLimpio = contenido?.Trim() ?? string.Empty;
            if (string.IsNullOrWhiteSpace(contenidoLimpio) || contenidoLimpio.Length > 2000)
            {
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "El contenido del comentario es obligatorio y debe tener máximo 2000 caracteres.");
            }

            await using var tx = await _db.Database.BeginTransactionAsync(cancellationToken);

            var comentario = new Comentario
            {
                IdIncidencia = idIncidencia,
                IdUsuario = usuario.IdUsuario,
                IdTipoComentario = idTipoComentario,
                Contenido = contenidoLimpio
            };
            _db.Comentarios.Add(comentario);
            await _db.SaveChangesAsync(cancellationToken);

            foreach (var prep in preparados)
            {
                _db.Evidencias.Add(new Evidencia
                {
                    IdComentario = comentario.IdComentario,
                    UrlArchivo = prep.Clave!,
                    NombreOriginal = prep.NombreOriginal,
                    TipoMime = prep.Mime,
                    Bytes = prep.Bytes.Length,
                    HashSha256 = prep.HashSha256
                });
            }

            await _db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);

            var autor = await _db.Usuarios.AsNoTracking()
                .Where(x => x.IdUsuario == usuario.IdUsuario)
                .Select(x => new { x.Nombre, x.Apellido })
                .SingleAsync(cancellationToken);

            var evidenciasGuardadas = await _db.Evidencias.AsNoTracking()
                .Where(x => x.IdComentario == comentario.IdComentario)
                .OrderBy(x => x.IdEvidencia)
                .Select(x => new EvidenciaResponse(x.IdEvidencia, _storage.ObtenerUrlPublica(x.UrlArchivo), x.NombreOriginal, x.TipoMime, x.Bytes))
                .ToListAsync(cancellationToken);

            return new ComentarioResponse(
                comentario.IdComentario,
                comentario.IdIncidencia,
                comentario.IdUsuario,
                autor.Nombre,
                ObtenerInicial(autor.Apellido),
                comentario.IdTipoComentario,
                ((TipoComentario)comentario.IdTipoComentario).ToString(),
                comentario.Contenido,
                comentario.Fecha,
                evidenciasGuardadas);
        }
        catch
        {
            foreach (var clave in clavesGuardadas)
            {
                try
                {
                    await _storage.EliminarAsync(clave, CancellationToken.None);
                }
                                catch (Exception ex)
                {
                    LogCompensacionFallida(_logger, clave, ex);
                }
            }

            throw;
        }
    }

    private static void ValidarTipoPorRol(string rol, byte idTipoComentario)
    {
        var esCiudadano = string.Equals(rol, Rol.Ciudadano.ToString(), StringComparison.Ordinal);
        var esAutoridad = string.Equals(rol, Rol.Autoridad.ToString(), StringComparison.Ordinal);
        if (!esCiudadano && !esAutoridad)
        {
            throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "No tiene permisos para comentar.");
        }

        var tipo = (TipoComentario)idTipoComentario;
        if (esCiudadano)
        {
            if (tipo is not (TipoComentario.General or TipoComentario.Avance or TipoComentario.PropuestaResolucion))
            {
                throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "El tipo de comentario no es válido para su rol.");
            }

            return;
        }

        // Autoridad: solo 1 y 2
        if (tipo is not (TipoComentario.General or TipoComentario.Avance))
        {
            throw ApiException.Forbidden(ErrorCodes.NoAutorizado, "El tipo de comentario no es válido para su rol.");
        }
    }

    private static TipoImagenDetectado? DetectarTipo(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
        {
            return new TipoImagenDetectado("image/jpeg", ".jpg");
        }

        if (bytes.Length >= 8
            && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47
            && bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
        {
            return new TipoImagenDetectado("image/png", ".png");
        }

        if (bytes.Length >= 12
            && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46
            && bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
        {
            return new TipoImagenDetectado("image/webp", ".webp");
        }

        return null;
    }

    private static byte[] ReencodeSinMetadatos(byte[] bytes, TipoImagenDetectado tipo)
    {
        using var image = Image.Load<Rgba32>(bytes);
        if (image.Width <= 0 || image.Height <= 0 || image.Width > MaxDimensionPx || image.Height > MaxDimensionPx)
        {
            throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "Las dimensiones de la imagen no son válidas.");
        }

        // Quitar metadatos EXIF/GPS y otros perfiles.
        image.Metadata.ExifProfile = null;
        image.Metadata.IccProfile = null;
        image.Metadata.XmpProfile = null;
        image.Metadata.IptcProfile = null;
        image.Metadata.CicpProfile = null;

        using var output = new MemoryStream();
        switch (tipo.Mime)
        {
            case "image/jpeg":
                image.Save(output, new JpegEncoder { Quality = 90 });
                break;
            case "image/png":
                image.Save(output, new PngEncoder());
                break;
            case "image/webp":
                image.Save(output, new WebpEncoder());
                break;
            default:
                throw ApiException.BadRequest(ErrorCodes.SolicitudInvalida, "Tipo de imagen no soportado.");
        }

        return output.ToArray();
    }

    private static string SanitizarNombreOriginal(string? nombreOriginal, string extension)
    {
        var nombre = string.IsNullOrWhiteSpace(nombreOriginal) ? $"evidencia{extension}" : Path.GetFileName(nombreOriginal);
        var limpio = new string(nombre.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(limpio))
        {
            limpio = $"evidencia{extension}";
        }

        if (limpio.Length > 255)
        {
            limpio = limpio[..255];
        }

        return limpio;
    }

    private static string ObtenerInicial(string? apellido)
    {
        return string.IsNullOrWhiteSpace(apellido) ? string.Empty : apellido.Trim()[..1].ToUpperInvariant();
    }

    private sealed record TipoImagenDetectado(string Mime, string Extension);

    private sealed class EvidenciaPreparada
    {
        public EvidenciaPreparada(byte[] bytes, string nombreOriginal, string mime, string extension, string hashSha256)
        {
            Bytes = bytes;
            NombreOriginal = nombreOriginal;
            Mime = mime;
            Extension = extension;
            HashSha256 = hashSha256;
        }

        public byte[] Bytes { get; }
        public string NombreOriginal { get; }
        public string Mime { get; }
        public string Extension { get; }
        public string HashSha256 { get; }
        public string? Clave { get; set; }
    }

    [LoggerMessage(EventId = 1, Level = LogLevel.Warning, Message = "No se pudo compensar archivo de evidencia {Clave}")]
    private static partial void LogCompensacionFallida(ILogger logger, string clave, Exception exception);
}
