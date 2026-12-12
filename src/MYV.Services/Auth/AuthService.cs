using Microsoft.AspNetCore.Identity;
using MYV.Entities.Patients;
using MYV.Entities.Users;
using MYV.Repository;
using MYV.Services.Auth.Dtos;
using MYV.Services.Common;

namespace MYV.Services.Auth;

public class AuthService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _db;
    private readonly JwtTokenGenerator _tokenGenerator;

    public AuthService(UserManager<ApplicationUser> userManager, AppDbContext db, JwtTokenGenerator tokenGenerator)
    {
        _userManager = userManager;
        _db = db;
        _tokenGenerator = tokenGenerator;
    }

    public async Task<AuthResponseDto> RegisterAsync(RegisterRequestDto dto, CancellationToken ct = default)
    {
        var existing = await _userManager.FindByEmailAsync(dto.Email);
        if (existing is not null)
            throw new ConflictException("Ya existe un usuario con ese email.");

        var user = new ApplicationUser
        {
            UserName = dto.Email,
            Email = dto.Email,
        };
        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
            throw new BusinessRuleException(string.Join(" ", result.Errors.Select(e => e.Description)));

        await _userManager.AddToRoleAsync(user, Roles.Patient);

        _db.Patients.Add(new Patient
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            DocumentNumber = dto.DocumentNumber,
            Phone = dto.Phone,
            CreatedAt = DateTime.UtcNow,
        });
        await _db.SaveChangesAsync(ct);

        return await BuildResponseAsync(user);
    }

    public async Task<AuthResponseDto> LoginAsync(LoginRequestDto dto, CancellationToken ct = default)
    {
        var user = await _userManager.FindByEmailAsync(dto.Email);
        if (user is null || !await _userManager.CheckPasswordAsync(user, dto.Password))
            throw new BusinessRuleException("Credenciales inválidas.");

        return await BuildResponseAsync(user);
    }

    private async Task<AuthResponseDto> BuildResponseAsync(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);
        var token = _tokenGenerator.Generate(user, roles);
        return new AuthResponseDto
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            Email = user.Email ?? string.Empty,
            Roles = roles.ToList(),
        };
    }
}
