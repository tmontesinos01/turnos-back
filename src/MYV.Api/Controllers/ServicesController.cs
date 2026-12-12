using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MYV.Services.Catalog;
using MYV.Services.Catalog.Dtos;

namespace MYV.Api.Controllers;

/// <summary>Catálogo público de servicios.</summary>
[ApiController]
[Route("api/services")]
[AllowAnonymous]
public class ServicesController : ControllerBase
{
    private readonly CatalogService _catalog;

    public ServicesController(CatalogService catalog) => _catalog = catalog;

    /// <summary>Lista los servicios activos.</summary>
    /// <response code="200">Lista de servicios activos.</response>
    [HttpGet]
    [ProducesResponseType(typeof(IReadOnlyList<ServiceResponseDto>), StatusCodes.Status200OK)]
    public async Task<ActionResult<IReadOnlyList<ServiceResponseDto>>> List(CancellationToken ct)
        => Ok(await _catalog.ListActiveAsync(ct));

    /// <summary>Detalle de un servicio activo.</summary>
    /// <response code="200">Servicio encontrado.</response>
    /// <response code="404">No existe o está inactivo.</response>
    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(ServiceResponseDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ServiceResponseDto>> Get(Guid id, CancellationToken ct)
        => Ok(await _catalog.GetByIdAsync(id, ct));
}
