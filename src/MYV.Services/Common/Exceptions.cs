namespace MYV.Services.Common;

/// <summary>Recurso no encontrado → HTTP 404.</summary>
public class NotFoundException : Exception
{
    public NotFoundException(string message) : base(message) { }
}

/// <summary>Conflicto de estado o solapamiento → HTTP 409. Puede llevar una lista de conflictos en extensions.</summary>
public class ConflictException : Exception
{
    public IReadOnlyList<object>? Conflicts { get; }

    public ConflictException(string message, IEnumerable<object>? conflicts = null) : base(message)
        => Conflicts = conflicts?.ToList();
}

/// <summary>Regla de negocio violada (fecha pasada, servicio inactivo, fuera de agenda) → HTTP 422.</summary>
public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message) { }
}

/// <summary>El usuario autenticado no tiene permiso → HTTP 403.</summary>
public class ForbiddenException : Exception
{
    public ForbiddenException(string message) : base(message) { }
}
