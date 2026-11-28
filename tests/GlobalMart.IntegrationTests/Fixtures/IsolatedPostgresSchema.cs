using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace GlobalMart.IntegrationTests.Fixtures;

internal sealed class IsolatedPostgresSchema : IAsyncDisposable
{
    private readonly NpgsqlConnection _admin;
    public string Schema { get; }
    public string ConnectionString { get; }

    private IsolatedPostgresSchema(
        NpgsqlConnection admin,
        string schema,
        string connectionString)
    {
        _admin = admin;
        Schema = schema;
        ConnectionString = connectionString;
    }

    public static async Task<IsolatedPostgresSchema> CreateAsync(string prefix)
    {
        var connection = Environment.GetEnvironmentVariable("GLOBALMART_TEST_POSTGRES")
            ?? throw new InvalidOperationException(
                "Defina GLOBALMART_TEST_POSTGRES apuntando a PostgreSQL de pruebas.");
        var schema = prefix + "_" + Guid.NewGuid().ToString("N");
        var admin = new NpgsqlConnection(connection);
        await admin.OpenAsync();
        await using (var create = new NpgsqlCommand($"CREATE SCHEMA \"{schema}\"", admin))
            await create.ExecuteNonQueryAsync();

        var isolated = new NpgsqlConnectionStringBuilder(connection)
        {
            SearchPath = schema,
            Pooling = false
        }.ConnectionString;
        return new IsolatedPostgresSchema(admin, schema, isolated);
    }

    public DbContextOptions<TContext> Options<TContext>() where TContext : DbContext =>
        new DbContextOptionsBuilder<TContext>()
            .UseNpgsql(ConnectionString, postgres =>
                postgres.MigrationsHistoryTable("__EFMigrationsHistory", Schema))
            .Options;

    public async ValueTask DisposeAsync()
    {
        await using var drop = new NpgsqlCommand($"DROP SCHEMA \"{Schema}\" CASCADE", _admin);
        await drop.ExecuteNonQueryAsync();
        await _admin.DisposeAsync();
    }
}
