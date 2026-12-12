using System.Security.Claims;
using MYV.Services.Common;

namespace MYV.Api.Infrastructure;

public class HttpCurrentUser : ICurrentUser
{
    private readonly IHttpContextAccessor _accessor;

    public HttpCurrentUser(IHttpContextAccessor accessor) => _accessor = accessor;

    public string? UserId => _accessor.HttpContext?.User.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? _accessor.HttpContext?.User.FindFirstValue("sub");

    public bool IsInRole(string role) => _accessor.HttpContext?.User.IsInRole(role) ?? false;
}
