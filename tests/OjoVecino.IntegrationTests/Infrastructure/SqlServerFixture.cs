using Microsoft.Data.SqlClient;
using Testcontainers.MsSql;

namespace OjoVecino.IntegrationTests.Infrastructure;

public sealed class SqlServerFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _container = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest")
        .Build();

    public string ConnectionString { get; private set; } = string.Empty;

    public async Task InitializeAsync()
    {
        await _container.StartAsync();

        var masterConnectionString = _container.GetConnectionString();
        await EjecutarDdlAsync(masterConnectionString);

        ConnectionString = new SqlConnectionStringBuilder(masterConnectionString)
        {
            InitialCatalog = "OjoVecino"
        }.ConnectionString;
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }

    private static async Task EjecutarDdlAsync(string connectionString)
    {
        var ddlPath = ObtenerRutaDdl();
        var script = await File.ReadAllTextAsync(ddlPath);
        var batches = SepararBatches(script);

        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();

        foreach (var batch in batches)
        {
            if (string.IsNullOrWhiteSpace(batch))
            {
                continue;
            }

            await using var command = connection.CreateCommand();
            command.CommandText = batch;
            command.CommandTimeout = 120;
            await command.ExecuteNonQueryAsync();
        }
    }

    private static List<string> SepararBatches(string script)
    {
        var lines = script.Replace("\r\n", "\n").Split('\n');
        var batches = new List<string>();
        var current = new List<string>();

        foreach (var line in lines)
        {
            if (line.Trim().Equals("GO", StringComparison.OrdinalIgnoreCase))
            {
                var batch = string.Join(Environment.NewLine, current).Trim();
                if (!string.IsNullOrWhiteSpace(batch))
                {
                    batches.Add(batch);
                }

                current.Clear();
                continue;
            }

            current.Add(line);
        }

        var last = string.Join(Environment.NewLine, current).Trim();
        if (!string.IsNullOrWhiteSpace(last))
        {
            batches.Add(last);
        }

        return batches;
    }

    private static string ObtenerRutaDdl()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            var candidate = Path.Combine(directory.FullName, "database", "01_ojo_vecino_ddl.sql");
            if (File.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new FileNotFoundException("No se encontró el archivo database/01_ojo_vecino_ddl.sql.");
    }
}
