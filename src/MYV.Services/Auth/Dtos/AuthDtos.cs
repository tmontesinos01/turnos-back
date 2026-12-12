using System.ComponentModel.DataAnnotations;

namespace MYV.Services.Auth.Dtos;

/// <summary>Datos de registro de un nuevo paciente.</summary>
public class RegisterRequestDto
{
    /// <example>maria@example.com</example>
    [Required, EmailAddress]
    public string Email { get; set; } = null!;

    /// <example>Clave123!</example>
    [Required, MinLength(6)]
    public string Password { get; set; } = null!;

    /// <example>María</example>
    [Required, MaxLength(100)]
    public string FirstName { get; set; } = null!;

    /// <example>Gómez</example>
    [Required, MaxLength(100)]
    public string LastName { get; set; } = null!;

    /// <example>30123456</example>
    [Required, MaxLength(50)]
    public string DocumentNumber { get; set; } = null!;

    /// <example>+54 9 11 5555-5555</example>
    [MaxLength(50)]
    public string? Phone { get; set; }
}

/// <summary>Credenciales de inicio de sesión.</summary>
public class LoginRequestDto
{
    /// <example>paciente@myv.local</example>
    [Required, EmailAddress]
    public string Email { get; set; } = null!;

    /// <example>Clave123!</example>
    [Required]
    public string Password { get; set; } = null!;
}

/// <summary>Respuesta de autenticación con el JWT.</summary>
public class AuthResponseDto
{
    /// <example>eyJhbGciOiJIUzI1NiIs...</example>
    public string Token { get; set; } = null!;

    /// <example>2026-12-11T14:00:00Z</example>
    public DateTime ExpiresAt { get; set; }

    /// <example>maria@example.com</example>
    public string Email { get; set; } = null!;

    /// <example>Patient</example>
    public IReadOnlyList<string> Roles { get; set; } = Array.Empty<string>();
}
