using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Services.Auth;
using MYV.Services.Auth.Dtos;

namespace MYV.Api.Controllers;

/// <summary>Registro e inicio de sesión.</summary>
[ApiController]
[Route("api/auth")]
[AllowAnonymous]
public class AuthController : ControllerBase
{
    private readonly AuthService _auth;

    public AuthController(AuthService auth) => _auth = auth;

    /// <summary>Registra un paciente nuevo (usuario + Patient, rol Patient) y devuelve un JWT.</summary>
    /// <response code="200">Registro exitoso; devuelve el token.</response>
    /// <response code="400">Datos inválidos.</response>
    /// <response code="409">El email ya está registrado.</response>
    /// <response code="422">La contraseña no cumple la política.</response>
    [HttpPost("register")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AuthResponseDto>> Register(RegisterRequestDto dto, CancellationToken ct)
        => Ok(await _auth.RegisterAsync(dto, ct));

    /// <summary>Inicia sesión y devuelve un JWT (claims sub, email, role).</summary>
    /// <response code="200">Login exitoso.</response>
    /// <response code="400">Datos inválidos.</response>
    /// <response code="422">Credenciales inválidas.</response>
    [HttpPost("login")]
    [ProducesResponseType(typeof(AuthResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AuthResponseDto>> Login(LoginRequestDto dto, CancellationToken ct)
        => Ok(await _auth.LoginAsync(dto, ct));
}
