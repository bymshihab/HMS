using System.ComponentModel.DataAnnotations;
using Hms.Api.Common;
using Hms.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Hms.Api.Core;

public record LoginRequest([Required, EmailAddress] string Email, [Required] string Password, int? BranchId);
public record RefreshRequest([Required] string RefreshToken);
public record BranchDto(int Id, string Code, string Name);
public record UserDto(Guid Id, string Email, string FullName, string[] Roles, BranchDto[] Branches, int ActiveBranchId);
public record AuthResponse(string AccessToken, DateTime AccessTokenExpiresAt, string RefreshToken, UserDto User);

[ApiController, Route("api/auth")]
public class AuthController(HmsDbContext db, UserManager<AppUser> users, TokenService tokens, ICurrentUser current)
    : ControllerBase
{
    [AllowAnonymous, HttpPost("login")]
    public async Task<ActionResult<AuthResponse>> Login(LoginRequest req, CancellationToken ct)
    {
        // One message for every failure so the response does not reveal which accounts exist or are locked.
        var invalid = Problem("Invalid email or password.", statusCode: StatusCodes.Status401Unauthorized);
        var user = await users.FindByEmailAsync(req.Email);
        if (user is null || await users.IsLockedOutAsync(user)) return invalid;
        if (!await users.CheckPasswordAsync(user, req.Password))
        {
            await users.AccessFailedAsync(user);
            return invalid;
        }
        await users.ResetAccessFailedCountAsync(user);

        var branches = await BranchesOf(user.Id, ct);
        var active = req.BranchId is { } wanted
            ? branches.FirstOrDefault(b => b.Branch.Id == wanted)
            : branches.OrderByDescending(b => b.IsDefault).FirstOrDefault();
        if (active.Branch is null)
            return Problem("No access to the requested branch.", statusCode: StatusCodes.Status403Forbidden);

        // The caller is not authenticated yet, so name the user explicitly.
        var audit = db.Audit(AuditAction.Login, nameof(AppUser), user.Id);
        audit.UserId = user.Id;
        audit.BranchId = active.Branch.Id;
        return await IssueAsync(user, active.Branch.Id, branches, ct);
    }

    [AllowAnonymous, HttpPost("refresh")]
    public async Task<ActionResult<AuthResponse>> Refresh(RefreshRequest req, CancellationToken ct)
    {
        var hash = TokenService.Hash(req.RefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) return Unauthorized();

        if (stored.RevokedAt is not null)
        {
            // A rotated token came back: assume theft and end every session of this user.
            await db.RefreshTokens.Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow), ct);
            return Unauthorized();
        }
        if (stored.ExpiresAt < DateTime.UtcNow) return Unauthorized();

        var user = await users.FindByIdAsync(stored.UserId.ToString());
        var branches = await BranchesOf(stored.UserId, ct);
        if (user is null || await users.IsLockedOutAsync(user) || branches.All(b => b.Branch.Id != stored.BranchId))
            return Unauthorized();

        stored.RevokedAt = DateTime.UtcNow;
        return await IssueAsync(user, stored.BranchId, branches, ct);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(RefreshRequest req, CancellationToken ct)
    {
        var hash = TokenService.Hash(req.RefreshToken);
        await db.RefreshTokens.Where(t => t.TokenHash == hash && t.UserId == current.UserId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, DateTime.UtcNow), ct);
        return NoContent();
    }

    [HttpGet("me")]
    public async Task<ActionResult<UserDto>> Me(CancellationToken ct)
    {
        var user = await users.FindByIdAsync(current.UserId!.Value.ToString());
        if (user is null) return Unauthorized();
        return await ToDto(user, current.BranchId!.Value, await BranchesOf(user.Id, ct));
    }

    private async Task<List<(Branch Branch, bool IsDefault)>> BranchesOf(Guid userId, CancellationToken ct) =>
        (await db.UserBranches.Where(ub => ub.UserId == userId)
            .Join(db.Branches.Where(b => b.IsActive), ub => ub.BranchId, b => b.Id, (ub, b) => new { b, ub.IsDefault })
            .ToListAsync(ct))
        .Select(x => (x.b, x.IsDefault)).ToList();

    private async Task<UserDto> ToDto(AppUser user, int activeBranchId, List<(Branch Branch, bool IsDefault)> branches) =>
        new(user.Id, user.Email!, user.FullName, [.. await users.GetRolesAsync(user)],
            [.. branches.Select(b => new BranchDto(b.Branch.Id, b.Branch.Code, b.Branch.Name))], activeBranchId);

    /// <summary>Saves the new refresh token (and any pending audit/revocation) and builds the response.</summary>
    private async Task<AuthResponse> IssueAsync(AppUser user, int activeBranchId,
        List<(Branch Branch, bool IsDefault)> branches, CancellationToken ct)
    {
        var dto = await ToDto(user, activeBranchId, branches);
        var (access, expires) = tokens.CreateAccessToken(user, dto.Roles, branches.Select(b => b.Branch.Id), activeBranchId);
        var (refresh, hash, refreshExpires) = tokens.CreateRefreshToken();
        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = user.Id, TokenHash = hash, BranchId = activeBranchId,
            CreatedAt = DateTime.UtcNow, ExpiresAt = refreshExpires,
        });
        await db.SaveChangesAsync(ct);
        return new AuthResponse(access, expires, refresh, dto);
    }
}
