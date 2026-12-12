using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Services.Availability;
using MYV.Services.Availability.Dtos;

namespace MYV.Api.Controllers;

/// <summary>Disponibilidad pública de turnos.</summary>
[ApiController]
[Route("api/availability")]
[AllowAnonymous]
public class AvailabilityController : ControllerBase
{
    private readonly AvailabilityService _availability;

    public AvailabilityController(AvailabilityService availability) => _availability = availability;

    /// <summary>
    /// Slots disponibles para un servicio en una fecha local de la clínica (YYYY-MM-DD).
    /// Excluye slots pasados, fuera del horizonte de reserva, y solapados con turnos
    /// aprobados o bloqueos. Las solicitudes Pending no restan disponibilidad.
    /// </summary>
    /// <param name="serviceId">Id del servicio.</param>
    /// <param name="date">Fecha local de la clínica.</param>
    /// <param name="ct">Token de cancelación.</param>
    /// <response code="200">Lista de slots (StartAt/EndAt en UTC).</response>
    /// <response code="400">Parámetros inválidos.</response>
    /// <response code="404">Servicio inexistente o inactivo.</response>
    [HttpGet]
    [ProducesResponseType(typeof(AvailabilityResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AvailabilityResponseDto>> Get(
        [FromQuery] Guid serviceId, [FromQuery] DateOnly date, CancellationToken ct)
        => Ok(await _availability.GetAvailabilityAsync(serviceId, date, ct));
}
