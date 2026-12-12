using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Entities.Appointments;
using MYV.Services.Appointments;
using MYV.Services.Appointments.Dtos;

namespace MYV.Api.Controllers;

/// <summary>Gestión de solicitudes y turnos por staff (Admin/Reception).</summary>
[ApiController]
[Route("api/admin/appointments")]
[Authorize(Policy = "StaffOnly")]
public class AdminAppointmentsController : ControllerBase
{
    private readonly AppointmentAdminService _admin;

    public AdminAppointmentsController(AppointmentAdminService admin) => _admin = admin;

    /// <summary>Lista solicitudes con filtros opcionales. date es fecha local de la clínica.</summary>
    /// <response code="200">Lista filtrada.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    [HttpGet("requests")]
    [ProducesResponseType(typeof(IReadOnlyList<AppointmentResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AppointmentResponseDto>>> ListRequests(
        [FromQuery] AppointmentStatus? status, [FromQuery] DateOnly? date,
        [FromQuery] Guid? serviceId, CancellationToken ct)
        => Ok(await _admin.ListRequestsAsync(status, date, serviceId, ct));

    /// <summary>Agenda de turnos Approved entre dos instantes UTC.</summary>
    /// <response code="200">Turnos aprobados en el rango.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AppointmentResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AppointmentResponseDto>>> ListAgenda(
        [FromQuery] DateTimeOffset from, [FromQuery] DateTimeOffset to, CancellationToken ct)
        => Ok(await _admin.ListAgendaAsync(from, to, ct));

    /// <summary>
    /// Aprueba una solicitud Pending. Revalida agenda y solapamientos dentro de una
    /// transacción Serializable con reintentos; si el horario ya pasó, la marca Expired.
    /// </summary>
    /// <response code="200">Solicitud aprobada.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">No está Pending, venció, o se solapa con aprobado/bloqueo.</response>
    [HttpPatch("requests/{id:guid}/approve")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> Approve(Guid id, CancellationToken ct)
        => Ok(await _admin.ApproveAsync(id, ct));

    /// <summary>Rechaza una solicitud Pending (motivo obligatorio).</summary>
    /// <response code="200">Solicitud rechazada.</response>
    /// <response code="400">Motivo faltante o inválido.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">No está Pending.</response>
    [HttpPatch("requests/{id:guid}/reject")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> Reject(Guid id, RejectAppointmentRequestDto dto, CancellationToken ct)
        => Ok(await _admin.RejectAsync(id, dto, ct));

    /// <summary>Cancela una solicitud Pending o un turno Approved futuro (motivo opcional).</summary>
    /// <response code="200">Turno cancelado.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="404">No existe.</response>
    /// <response code="409">Estado final o turno ya pasado.</response>
    [HttpPatch("{id:guid}/cancel")]
    [ProducesResponseType(typeof(AppointmentDetailResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AppointmentDetailResponseDto>> Cancel(Guid id, CancelAppointmentRequestDto dto, CancellationToken ct)
        => Ok(await _admin.CancelAsync(id, dto, ct));
}
