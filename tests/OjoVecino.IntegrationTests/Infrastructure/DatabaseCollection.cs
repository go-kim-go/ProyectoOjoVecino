namespace OjoVecino.IntegrationTests.Infrastructure;

#pragma warning disable CA1711 // xUnit collection fixture naming convention
[CollectionDefinition(Name)]
public sealed class DatabaseCollection : ICollectionFixture<SqlServerFixture>
#pragma warning restore CA1711
{
    public const string Name = "Database";
}
