using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OjoVecino.Infrastructure.Persistence;

namespace OjoVecino.IntegrationTests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;
    private readonly string? _storageRoot;

    public ApiFactory(string connectionString, string? storageRoot = null)
    {
        _connectionString = connectionString;
        _storageRoot = storageRoot;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            var values = new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TEST_ONLY_KEY_MINIMO_32_BYTES_1234567890!",
                ["Jwt:Issuer"] = "OjoVecino",
                ["Jwt:Audience"] = "OjoVecino.Clientes",
                ["ConnectionStrings:OjoVecinoDb"] = _connectionString
            };

            if (!string.IsNullOrWhiteSpace(_storageRoot))
            {
                values["Storage:RootPath"] = _storageRoot;
                values["Storage:PublicBaseUrl"] = "/archivos";
            }

            config.AddInMemoryCollection(values);
        });

        builder.ConfigureServices(services =>
        {
            var descriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<OjoVecinoDbContext>));
            if (descriptor is not null)
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<OjoVecinoDbContext>(options =>
                options.UseSqlServer(_connectionString, sql => sql.UseNetTopologySuite()));
        });
    }
}
