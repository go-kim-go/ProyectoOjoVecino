using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace OjoVecino.IntegrationTests;

public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public ApiFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Jwt:Key"] = "TEST_ONLY_KEY_MINIMO_32_BYTES_1234567890!",
                ["Jwt:Issuer"] = "OjoVecino",
                ["Jwt:Audience"] = "OjoVecino.Clientes",
                ["ConnectionStrings:OjoVecinoDb"] = _connectionString
            });
        });
    }
}
