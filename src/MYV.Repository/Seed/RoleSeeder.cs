using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Logging;
using MYV.Entities.Users;

namespace MYV.Repository.Seed;

/// <summary>Crea los roles en cualquier entorno (el registro de pacientes los necesita). Idempotente.</summary>
public static class RoleSeeder
{
    public static async Task SeedAsync(RoleManager<IdentityRole> roleManager, ILogger logger)
    {
        foreach (var role in Roles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                var result = await roleManager.CreateAsync(new IdentityRole(role));
                if (!result.Succeeded)
                    logger.LogWarning("No se pudo crear el rol {Role}: {Errors}",
                        role, string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }
    }
}
