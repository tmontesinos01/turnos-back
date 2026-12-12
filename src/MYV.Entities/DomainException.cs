namespace MYV.Entities;

/// <summary>
/// Error de dominio: transición de estado inválida u otra invariante violada.
/// Se mapea a HTTP 409 en la API.
/// </summary>
public class DomainException : Exception
{
    public DomainException(string message) : base(message) { }
}
