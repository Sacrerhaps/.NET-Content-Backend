namespace ContentBackend.Web.Tests.Infrastructure;

/// <summary>
/// Which database the integration tests run against.
///
/// By default a throwaway SQLite file, so the suite needs no server and no Docker. When the
/// environment variable <see cref="PostgresVariable"/> holds a PostgreSQL connection string,
/// the same tests run against that server instead, with the real migrations. CI uses this to
/// cover the production provider.
/// </summary>
public sealed class TestDatabase : IDisposable
{
    public const string PostgresVariable = "TEST_POSTGRES_CONNECTION";

    private readonly string? _file;

    public TestDatabase()
    {
        var postgres = Environment.GetEnvironmentVariable(PostgresVariable);
        if (!string.IsNullOrWhiteSpace(postgres))
        {
            Provider = "Postgres";
            ConnectionString = postgres;
        }
        else
        {
            _file = Path.Combine(Path.GetTempPath(), $"content-backend-tests-{Guid.NewGuid():N}.db");
            Provider = "Sqlite";
            ConnectionString = $"Data Source={_file};Default Timeout=30";
        }
    }

    private TestDatabase(string provider, string connectionString, string? file)
    {
        Provider = provider;
        ConnectionString = connectionString;
        _file = file;
    }

    /// <summary>
    /// A second, empty database of the same kind: a new file for SQLite, a new database name
    /// on the same server for PostgreSQL (EF creates a missing database when it migrates).
    /// For tests that must not share state with the rest of the suite.
    /// </summary>
    public TestDatabase CreateAnother()
    {
        if (!IsPostgres)
        {
            var file = Path.Combine(Path.GetTempPath(), $"content-backend-tests-{Guid.NewGuid():N}.db");
            return new TestDatabase("Sqlite", $"Data Source={file};Default Timeout=30", file);
        }

        var builder = new Npgsql.NpgsqlConnectionStringBuilder(ConnectionString)
        {
            Database = "seed_" + Guid.NewGuid().ToString("N"),
        };
        return new TestDatabase("Postgres", builder.ConnectionString, null);
    }

    public string Provider { get; }

    public string ConnectionString { get; }

    public bool IsPostgres => Provider == "Postgres";

    public void Dispose()
    {
        if (_file is null)
        {
            return;
        }

        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var path in new[] { _file, _file + "-wal", _file + "-shm" })
        {
            try
            {
                File.Delete(path);
            }
            catch (IOException)
            {
                // A leftover temp file is harmless.
            }
        }
    }
}
