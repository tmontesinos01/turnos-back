namespace MYV.Services.Common;

/// <summary>Usuario autenticado actual, implementado en la capa Api sobre HttpContext.</summary>
public interface ICurrentUser
{
    /// <summary>Claim sub del JWT (Id de ApplicationUser). Null si no autenticado.</summary>
    string? UserId { get; }
    bool IsInRole(string role);
}
