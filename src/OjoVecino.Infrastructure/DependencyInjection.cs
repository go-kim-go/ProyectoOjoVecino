using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Infrastructure.Persistence;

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

        return services;
    }
}
