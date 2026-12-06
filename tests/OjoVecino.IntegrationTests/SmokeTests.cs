using System.Net;
using OjoVecino.IntegrationTests.Infrastructure;

namespace OjoVecino.IntegrationTests;

[Collection(DatabaseCollection.Name)]
#pragma warning disable CA1001 // Disposed in DisposeAsync
public sealed class SmokeTests : IAsyncLifetime
#pragma warning restore CA1001
{
    private readonly SqlServerFixture _fixture;
    private ApiFactory _factory = default!;
    private HttpClient _client = default!;

    public SmokeTests(SqlServerFixture fixture)
    {
        _fixture = fixture;
    }

    public Task InitializeAsync()
    {
        _factory = new ApiFactory(_fixture.ConnectionString);
        _client = _factory.CreateClient();
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        _client.Dispose();
        _factory.Dispose();
        return Task.CompletedTask;
    }

    [Fact]
    public async Task HealthReturnsOk()
    {
        HttpResponseMessage response = null!;
        string body = string.Empty;

        for (var attempt = 0; attempt < 5; attempt++)
        {
            response = await _client.GetAsync("/health");
            body = await response.Content.ReadAsStringAsync();

            if (response.StatusCode == HttpStatusCode.OK)
            {
                break;
            }

            await Task.Delay(TimeSpan.FromSeconds(2));
        }

        Assert.True(response.StatusCode == HttpStatusCode.OK, $"Health={(int)response.StatusCode}. Body={body}");
    }

    [Fact]
    public async Task SwaggerJsonInDevelopmentReturnsOk()
    {
        var response = await _client.GetAsync("/swagger/v1/swagger.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"openapi\"", content);
        Assert.Contains("Ojo Vecino API", content);
    }
}
