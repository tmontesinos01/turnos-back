using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MYV.Entities.Agenda;
using MYV.Entities.Catalog;
using MYV.Entities.Patients;
using MYV.Entities.Users;
using MYV.Repository;
using Xunit;

namespace MYV.IntegrationTests;

/// <summary>
/// Fixture compartido: una sola base myv_test recreada, seedeado directo por DbContext/UserManager.
/// Las clases del collection corren en serie (misma base).
/// </summary>
public class MyvFixture : IAsyncLifetime
{
    public MyvApiFactory Factory { get; } = new();
    public Guid ActiveServiceId { get; private set; }
    public Guid InactiveServiceId { get; private set; }
    public Guid ActiveService2Id { get; private set; }

    public async Task InitializeAsync()
    {
        await Factory.ResetDatabaseAsync();

        // Crear el host (corre RoleSeeder) y luego sembrar datos de test.
        _ = Factory.CreateClient();
        using var scope = Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ActiveServiceId = Guid.NewGuid();
        InactiveServiceId = Guid.NewGuid();
        ActiveService2Id = Guid.NewGuid();
        db.Services.AddRange(
            new Service { Id = ActiveServiceId, Name = "Consulta de prueba", DurationMinutes = 30, IsActive = true },
            new Service { Id = ActiveService2Id, Name = "Control de prueba", DurationMinutes = 45, IsActive = true },
            new Service { Id = InactiveServiceId, Name = "Servicio inactivo", DurationMinutes = 30, IsActive = false });

        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            db.ProfessionalAvailabilities.Add(new ProfessionalAvailability { Id = Guid.NewGuid(), DayOfWeek = day, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(13, 0), IsActive = true });
            db.ProfessionalAvailabilities.Add(new ProfessionalAvailability { Id = Guid.NewGuid(), DayOfWeek = day, StartTime = new TimeOnly(15, 0), EndTime = new TimeOnly(19, 0), IsActive = true });
        }
        db.ProfessionalAvailabilities.Add(new ProfessionalAvailability { Id = Guid.NewGuid(), DayOfWeek = DayOfWeek.Saturday, StartTime = new TimeOnly(9, 0), EndTime = new TimeOnly(12, 0), IsActive = true });
        await db.SaveChangesAsync();

        await CreateUserAsync(userManager, db, "admin@test.local", Roles.Admin, "Admin123!");
        await CreateUserAsync(userManager, db, "reception@test.local", Roles.Reception, "Recep123!");
    }

    private static async Task CreateUserAsync(UserManager<ApplicationUser> userManager, AppDbContext db,
        string email, string role, string password, string? document = null)
    {
        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException($"No se pudo crear {email}: {string.Join(";", result.Errors.Select(e => e.Description))}");
        await userManager.AddToRoleAsync(user, role);
        if (role == Roles.Patient)
        {
            db.Patients.Add(new Patient
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                FirstName = "Test",
                LastName = "Patient",
                DocumentNumber = document ?? Guid.NewGuid().ToString("N")[..8],
                CreatedAt = DateTime.UtcNow,
            });
            await db.SaveChangesAsync();
        }
    }

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
    }
}

[CollectionDefinition("MyvDb")]
public class MyvDbCollection : ICollectionFixture<MyvFixture>;
