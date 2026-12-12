using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MYV.Entities.Agenda;
using MYV.Entities.Catalog;
using MYV.Entities.Patients;
using MYV.Entities.Users;

namespace MYV.Repository.Seed;

/// <summary>
/// Seeder solo para Development. Idempotente; no corre si hay migraciones pendientes.
/// Las contraseñas de los usuarios demo vienen de config (Seed:*, user-secrets).
/// </summary>
public class DevelopmentSeeder
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IConfiguration _configuration;
    private readonly ILogger<DevelopmentSeeder> _logger;

    private static readonly (string Name, string Description, int Duration)[] Services =
    {
        ("Consulta odontológica", "Evaluación y diagnóstico odontológico.", 30),
        ("Limpieza dental", "Limpieza profesional y profilaxis.", 45),
        ("Blanqueamiento dental", "Sesión de blanqueamiento dental.", 60),
        ("Ortodoncia", "Control y ajuste de ortodoncia.", 45),
        ("Implantes dentales", "Atención de implantes dentales.", 60),
        ("Estética facial", "Tratamiento de estética facial.", 45),
    };

    public DevelopmentSeeder(AppDbContext db, UserManager<ApplicationUser> userManager,
        IConfiguration configuration, ILogger<DevelopmentSeeder> logger)
    {
        _db = db;
        _userManager = userManager;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken ct = default)
    {
        if ((await _db.Database.GetPendingMigrationsAsync(ct)).Any())
        {
            _logger.LogWarning("Hay migraciones pendientes; se omite el seed. Ejecutá dotnet ef database update.");
            return;
        }

        await SeedServicesAsync(ct);
        await SeedAvailabilityAsync(ct);
        await SeedUserAsync("admin@myv.local", Roles.Admin, "Seed:AdminPassword", ct);
        await SeedUserAsync("recepcion@myv.local", Roles.Reception, "Seed:ReceptionPassword", ct);
        await SeedUserAsync("paciente@myv.local", Roles.Patient, "Seed:PatientPassword", ct);
    }

    private async Task SeedServicesAsync(CancellationToken ct)
    {
        if (await _db.Services.AnyAsync(ct))
            return;
        foreach (var (name, description, duration) in Services)
            _db.Services.Add(new Service { Id = Guid.NewGuid(), Name = name, Description = description, DurationMinutes = duration, IsActive = true });
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Servicios sembrados.");
    }

    private async Task SeedAvailabilityAsync(CancellationToken ct)
    {
        if (await _db.ProfessionalAvailabilities.AnyAsync(ct))
            return;
        var windows = new List<ProfessionalAvailability>();
        void Add(DayOfWeek day, string start, string end) => windows.Add(new ProfessionalAvailability
        {
            Id = Guid.NewGuid(),
            DayOfWeek = day,
            StartTime = TimeOnly.Parse(start),
            EndTime = TimeOnly.Parse(end),
            IsActive = true,
        });

        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
        {
            Add(day, "09:00", "13:00");
            Add(day, "15:00", "19:00");
        }
        Add(DayOfWeek.Saturday, "09:00", "12:00");

        _db.ProfessionalAvailabilities.AddRange(windows);
        await _db.SaveChangesAsync(ct);
        _logger.LogInformation("Agenda sembrada.");
    }

    private async Task SeedUserAsync(string email, string role, string passwordKey, CancellationToken ct)
    {
        if (await _userManager.FindByEmailAsync(email) is not null)
            return;

        var password = _configuration[passwordKey];
        if (string.IsNullOrEmpty(password))
        {
            _logger.LogWarning("Falta {Key} en config; no se crea el usuario {Email}.", passwordKey, email);
            return;
        }

        var user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true };
        var result = await _userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            _logger.LogWarning("No se pudo crear {Email}: {Errors}", email, string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }
        await _userManager.AddToRoleAsync(user, role);

        if (role == Roles.Patient)
        {
            _db.Patients.Add(new Patient
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                FirstName = "Paciente",
                LastName = "Demo",
                DocumentNumber = "00000001",
                Phone = "+54 9 11 0000-0000",
                CreatedAt = DateTime.UtcNow,
            });
            await _db.SaveChangesAsync(ct);
        }
        _logger.LogInformation("Usuario {Email} sembrado con rol {Role}.", email, role);
    }
}
