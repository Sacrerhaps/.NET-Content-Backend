using Xunit;

namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// One database plus one booted application, shared by the whole integration collection.
/// xunit runs the classes of a single collection in series, so tests rely on a stable shared
/// database without cross-test races; state that would collide (form rows, users, settings)
/// is isolated by using unique keys per test.
/// </summary>
public sealed class IntegrationFixture : IAsyncLifetime, IDisposable
{
    private readonly TestDatabase _database = new();

    public ContentBackendAppFactory Factory { get; private set; } = null!;

    public TestDatabase Database => _database;

    public bool IsPostgres => _database.IsPostgres;

    public Task InitializeAsync()
    {
        Factory = new ContentBackendAppFactory(_database);

        // Force the host to build and start now (runs migrations or schema creation, and
        // seeding), so any startup failure surfaces here with a clear message rather than in
        // a test.
        _ = Factory.Services;
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        Factory.Dispose();
        return Task.CompletedTask;
    }

    public void Dispose() => _database.Dispose();
}

/// <summary>Binds every integration test class to the single shared fixture.</summary>
[CollectionDefinition(Name)]
public sealed class IntegrationCollection : ICollectionFixture<IntegrationFixture>
{
    public const string Name = "integration";
}
