namespace MYV.Services.Catalog.Dtos;

/// <summary>Servicio ofrecido por la clínica.</summary>
public class ServiceResponseDto
{
    /// <example>3fa85f64-5717-4562-b3fc-2c963f66afa6</example>
    public Guid Id { get; set; }

    /// <example>Consulta odontológica</example>
    public string Name { get; set; } = null!;

    /// <example>Evaluación y diagnóstico odontológico.</example>
    public string? Description { get; set; }

    /// <example>30</example>
    public int DurationMinutes { get; set; }

    /// <example>true</example>
    public bool IsActive { get; set; }
}
