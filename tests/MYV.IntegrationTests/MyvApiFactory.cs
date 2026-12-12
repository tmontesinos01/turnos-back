using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using MYV.Repository;

namespace MYV.IntegrationTests;

/// <summary>
/// WebApplicationFactory con entorno "Testing": base myv_test, Jwt de test,
/// PendingExpiration deshabilitado y TimeProvider fijo (FakeTimeProvider).
/// La fecha fija es lunes 2030-01-07 08:00 hora Buenos Aires (11:00 UTC).
/// </summary>
public class MyvApiFactory : WebApplicationFactory<Program>
{
    public const string DefaultTestConnection =
        "Host=localhost;Port=5433;Database=myv_test;Username=myv;Password=myv_dev_password";

    // Lunes 2030-01-07 08:00 (UTC-3) = 11:00 UTC.
    public static readonly DateTimeOffset FixedNow = new(2030, 1, 7, 11, 0, 0, TimeSpan.Zero);

    public string ConnectionString { get; } =
        Environment.GetEnvironmentVariable("MYV_TEST_CONNECTION") ?? DefaultTestConnection;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["Jwt:Key"] = "integration-tests-jwt-key-0123456789abcdef",
                ["Jwt:Issuer"] = "MYV.Api",
                ["Jwt:Audience"] = "MYV.Client",
                ["Jwt:ExpirationMinutes"] = "60",
                ["Clinic:PendingExpirationEnabled"] = "false",
                ["Clinic:TimeZoneId"] = "America/Argentina/Buenos_Aires",
            });
        });
        builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(new FakeTimeProvider(FixedNow));
        });
    }

    /// <summary>Recrea la base de test y aplica migraciones. Falla con mensaje claro si Postgres no está disponible.</summary>
    public async Task ResetDatabaseAsync()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;
        await using var db = new AppDbContext(options);
        try
        {
            await db.Database.EnsureDeletedAsync();
            await db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException(
                $"No se pudo preparar la base de tests ({ConnectionString}). " +
                "¿Está corriendo el Postgres de docker-compose? " +
                "Configurá MYV_TEST_CONNECTION si usa otra conexión.", ex);
        }
    }
}
