using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Services.Agenda;
using MYV.Services.Agenda.Dtos;

namespace MYV.Api.Controllers;

/// <summary>Gestión de la agenda del profesional (staff).</summary>
[ApiController]
[Route("api/admin/availability")]
[Authorize(Policy = "StaffOnly")]
public class AdminAvailabilityController : ControllerBase
{
    private readonly AgendaAdminService _agenda;

    public AdminAvailabilityController(AgendaAdminService agenda) => _agenda = agenda;

    /// <summary>Lista las franjas semanales vigentes (hora local).</summary>
    /// <response code="200">Franjas vigentes.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<AvailabilityWindowDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<AvailabilityWindowDto>>> Get(CancellationToken ct)
        => Ok(await _agenda.GetAvailabilityAsync(ct));

    /// <summary>
    /// Reemplaza toda la agenda semanal en una sola transacción.
    /// Las franjas del mismo día no pueden solaparse. Los turnos ya aprobados no se modifican.
    /// </summary>
    /// <response code="200">Agenda actualizada.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="422">Franjas inválidas o solapadas.</response>
    [HttpPut]
    [ProducesResponseType(typeof(IReadOnlyList<AvailabilityWindowDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<IReadOnlyList<AvailabilityWindowDto>>> Put(UpdateAvailabilityRequestDto dto, CancellationToken ct)
        => Ok(await _agenda.UpdateAvailabilityAsync(dto, ct));

    /// <summary>Lista los bloqueos vigentes o futuros.</summary>
    /// <response code="200">Bloqueos.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    [HttpGet("blocked-times")]
    [ProducesResponseType(typeof(IReadOnlyList<BlockedTimeResponseDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    public async Task<ActionResult<IReadOnlyList<BlockedTimeResponseDto>>> ListBlocked(CancellationToken ct)
        => Ok(await _agenda.ListBlockedTimesAsync(ct));

    /// <summary>
    /// Crea un bloqueo. Si se solapa con turnos aprobados devuelve 409 con la lista de conflictos.
    /// </summary>
    /// <response code="201">Bloqueo creado.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="409">Solapa turnos aprobados (extensions.conflicts).</response>
    /// <response code="422">Rango inválido o en el pasado.</response>
    [HttpPost("blocked-times")]
    [ProducesResponseType(typeof(BlockedTimeResponseDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<BlockedTimeResponseDto>> CreateBlocked(CreateBlockedTimeRequestDto dto, CancellationToken ct)
    {
        var created = await _agenda.CreateBlockedTimeAsync(dto, ct);
        return CreatedAtAction(nameof(ListBlocked), new { }, created);
    }

    /// <summary>Elimina un bloqueo.</summary>
    /// <response code="204">Eliminado.</response>
    /// <response code="401">Sin token.</response>
    /// <response code="403">No es staff.</response>
    /// <response code="404">No existe.</response>
    [HttpDelete("blocked-times/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteBlocked(Guid id, CancellationToken ct)
    {
        await _agenda.DeleteBlockedTimeAsync(id, ct);
        return NoContent();
    }
}
