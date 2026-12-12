using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Services.Appointments;
using MYV.Services.Appointments.Dtos;
using MYV.Services.Common;

namespace MYV.Api.Controllers;

/// <summary>Solicitudes de turno del paciente autenticado.</summary>
[ApiController]
[Route("api/appointments/requests")]
[Authorize]
public class AppointmentRequestsController : ControllerBase
{
    private readonly AppointmentRequestService _requests;
    private readonly ICurrentUser _currentUser;

    public AppointmentRequestsController(AppointmentRequestService requests, ICurrentUser currentUser)
    {
        _requests = requests;
        _currentUser = currentUser;
    }

    /// <summary>
    /// Crea una solicitud Pending. El StartAt debe coincidir exactamente con un slot
    /// de GET /api/availability. El paciente sale del claim sub del JWT.
    /// </summary>
    /// <response code="201">Solicitud creada en estado Pending.</response>
    /// <response code="400">Datos inválidos.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">Usuario sin paciente asociado o rol incorrecto.</response>
    /// <response code="404">Servicio inexistente.</response>
    /// <response code="409">Solapamiento con turno aprobado/bloqueo o con otra solicitud del paciente.</response>
    /// <response code="422">Servicio inactivo, fecha pasada, más allá del horizonte o fuera de agenda.</response>
    [HttpPost]
    [Authorize(Policy = "PatientOnly")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> Create(CreateAppointmentRequestDto dto, CancellationToken ct)
    {
        var created = await _requests.CreateAsync(dto, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>Lista las solicitudes del paciente autenticado.</summary>
    /// <response code="200">Lista de solicitudes propias.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">Rol incorrecto.</response>
    [HttpGet("me")]
    [Authorize(Policy = "PatientOnly")]
    [ProducesResponseType(typeof(IReadOnlyList<AppointmentResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AppointmentResponseDto>>> ListMine(CancellationToken ct)
        => Ok(await _requests.ListMineAsync(ct));

    /// <summary>
    /// Detalle de una solicitud. El dueño la ve siempre; staff (Admin/Reception) también.
    /// Otro paciente recibe 404 (no se revela la existencia).
    /// </summary>
    /// <response code="200">Solicitud encontrada.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="404">No existe o no es del paciente.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> GetById(Guid id, CancellationToken ct)
    {
        var isStaff = _currentUser.IsInRole(MYV.Entities.Users.Roles.Admin)
                      || _currentUser.IsInRole(MYV.Entities.Users.Roles.Reception);
        return Ok(await _requests.GetMineAsync(id, isStaff, ct));
    }

    /// <summary>Cancela una solicitud propia en estado Pending.</summary>
    /// <response code="200">Solicitud cancelada.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">Rol incorrecto.</response>
    /// <response code="404">No existe o no es del paciente.</response>
    /// <response code="409">La solicitud no está Pending.</response>
    [HttpPatch("{id:guid}/cancel")]
    [Authorize(Policy = "PatientOnly")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> Cancel(Guid id, CancelAppointmentRequestDto dto, CancellationToken ct)
        => Ok(await _requests.CancelMineAsync(id, dto, ct));
}
