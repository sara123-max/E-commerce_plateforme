using Microsoft.Extensions.Configuration;
using Npgsql;

namespace CleanArchitecture.Web.IntegrationTests.Isolation;

/// <summary>
/// Connection to the dedicated PostgreSQL TEST database (never the development database).
/// Configured outside the repository:
///   dotnet user-secrets set "ConnectionStrings:TestDb" "Host=localhost;Port=5432;Database=tunishop_tests;Username=postgres;Password=..." --id tunishop-tests
/// or the environment variable ConnectionStrings__TestDb (CI).
/// When it is not configured, the PostgreSQL tests are reported as IGNORED (never as passed).
/// </summary>
internal static class PostgresTestDatabase
{
    public const string UserSecretsId = "tunishop-tests";
    public const string ConnectionStringName = "TestDb";

    private static readonly Lazy<string?> Configured = new(() =>
        new ConfigurationBuilder()
            .AddUserSecrets(UserSecretsId)
            .AddEnvironmentVariables()
            .Build()
            .GetConnectionString(ConnectionStringName));

    public static string RequireConnectionString()
    {
        var connectionString = Configured.Value;

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Assert.Ignore("PostgreSQL test database not configured (ConnectionStrings:TestDb, user-secrets id "
                          + $"'{UserSecretsId}'). See docs/getting-started.md.");
        }

        // Safety net: these tests empty every table before each test.
        // Refuse to run against anything that is not clearly a test database.
        var database = new NpgsqlConnectionStringBuilder(connectionString).Database ?? string.Empty;
        if (!database.EndsWith("_tests", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Refusing to run destructive tests on database '{database}': its name must end with '_tests'.");
        }

        return connectionString!;
    }
}
