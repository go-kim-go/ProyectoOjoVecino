using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Domain.Entities;
using OjoVecino.Domain.Enums;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.Infrastructure.Services;

public sealed partial class AdminSeeder : IHostedService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AdminSeeder> _logger;

    public AdminSeeder(IServiceScopeFactory scopeFactory, IConfiguration configuration, ILogger<AdminSeeder> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<OjoVecinoDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher>();

        var existeAdmin = await db.Usuarios.AnyAsync(x => x.IdRol == (byte)Rol.Administrador, cancellationToken);
        if (existeAdmin)
        {
            return;
        }

        var email = (_configuration["Seed:AdminEmail"] ?? string.Empty).Trim().ToLowerInvariant();
        var password = _configuration["Seed:AdminPassword"] ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(password))
        {
            LogSinConfiguracion(_logger);
            return;
        }

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            LogConfiguracionIncompleta(_logger);
            return;
        }

        var nombre = _configuration["Seed:AdminNombre"] ?? "Administrador";
        var apellido = _configuration["Seed:AdminApellido"] ?? "Sistema";

        var admin = new Usuario
        {
            IdRol = (byte)Rol.Administrador,
            Nombre = nombre.Trim(),
            Apellido = apellido.Trim(),
            Email = email,
            PasswordHash = passwordHasher.Hash(password),
            Activo = true
        };

        db.Usuarios.Add(admin);
        await db.SaveChangesAsync(cancellationToken);
        LogAdminCreado(_logger);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [LoggerMessage(EventId = 1, Level = LogLevel.Information, Message = "Seeder admin: no hay configuración de admin inicial; se omite.")]
    private static partial void LogSinConfiguracion(ILogger logger);

    [LoggerMessage(EventId = 2, Level = LogLevel.Warning, Message = "Seeder admin: configuración incompleta (email o contraseña faltante); se omite.")]
    private static partial void LogConfiguracionIncompleta(ILogger logger);

    [LoggerMessage(EventId = 3, Level = LogLevel.Information, Message = "Seeder admin: administrador inicial creado.")]
    private static partial void LogAdminCreado(ILogger logger);
}
