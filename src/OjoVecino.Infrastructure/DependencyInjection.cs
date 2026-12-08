using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Application.Auth;
using OjoVecino.Application.Common.Interfaces;
using OjoVecino.Application.PuntosInteres;
using OjoVecino.Application.Incidencias;
using OjoVecino.Application.Votos;
using OjoVecino.Application.Comentarios;
using OjoVecino.Application.Usuarios;
using OjoVecino.Infrastructure.Persistence;
using OjoVecino.Infrastructure.Security;
using OjoVecino.Infrastructure.Services;

namespace OjoVecino.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("OjoVecinoDb");

        services.AddDbContext<OjoVecinoDbContext>(options =>
            options.UseSqlServer(connectionString, sqlOptions =>
                sqlOptions.UseNetTopologySuite()));

        services.AddHealthChecks()
            .AddDbContextCheck<OjoVecinoDbContext>("database");

        services.AddMemoryCache();
        services.AddSingleton<IPasswordHasher, BCryptPasswordHasher>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddSingleton<IRefreshTokenService, RefreshTokenService>();
        services.AddSingleton<IParametroSistemaProvider, ParametroSistemaProvider>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUsuarioService, UsuarioService>();
        services.AddScoped<ICatalogoService, CatalogoService>();
        services.AddScoped<ICategoriaService, CategoriaService>();
        services.AddScoped<IParametroSistemaService, ParametroSistemaService>();
        services.AddScoped<IPuntoInteresService, PuntoInteresService>();
        services.AddScoped<IIncidenciaService, IncidenciaService>();
        services.AddScoped<IVotoService, VotoService>();
        services.AddSingleton<LocalFileStorageService>();
        services.AddSingleton<IFileStorageService>(sp => sp.GetRequiredService<LocalFileStorageService>());
        services.AddScoped<IComentarioService, ComentarioService>();
        services.AddScoped<IRemocionIncidenciasService, RemocionIncidenciasService>();
        services.AddHostedService<RemocionIncidenciasWorker>();
        services.AddHostedService<ParametroSistemaStartupValidator>();
        services.AddHostedService<AdminSeeder>();

        return services;
    }
}
