using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TeleNexus.Application.Auth;
using TeleNexus.Application.Users;

namespace TeleNexus.Api.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Policy = AuthorizationPolicyNames.UsersRead)]
[ResponseCache(
    NoStore = true,
    Location = ResponseCacheLocation.None
)]
public sealed class UsersController : ControllerBase
{
    private readonly IUserDirectory _userDirectory;

    public UsersController(
        IUserDirectory userDirectory)
    {
        _userDirectory = userDirectory;
    }

    [HttpGet]
    public async Task<ActionResult<UserDirectoryPage>>
        GetUsers(
            [FromQuery] UserDirectoryQuery query,
            CancellationToken cancellationToken)
    {
        var result = await _userDirectory
            .GetUsersAsync(
                query,
                cancellationToken
            );

        return Ok(result);
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<UserDirectoryItem>>
        GetUserById(
            Guid id,
            CancellationToken cancellationToken)
    {
        var user = await _userDirectory
            .GetByIdAsync(
                id,
                cancellationToken
            );

        if (user is null)
        {
            return NotFound(new
            {
                message = "User not found."
            });
        }

        return Ok(user);
    }

    [HttpGet("roles")]
    public async Task<ActionResult<IReadOnlyList<string>>>
        GetRoles(
            CancellationToken cancellationToken)
    {
        var roles = await _userDirectory
            .GetRolesAsync(cancellationToken);

        return Ok(roles);
    }

    [HttpPost]
    public async Task<ActionResult<UserDirectoryItem>>
        CreateUser(
            [FromBody] CreateUserRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var user = await _userDirectory.CreateAsync(
                request,
                actor,
                cancellationToken);

            return CreatedAtAction(
                nameof(GetUserById),
                new
                {
                    id = user.Id
                },
                user);
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPut("{id:guid}/profile")]
    public async Task<ActionResult<UserDirectoryItem>>
        UpdateUser(
            Guid id,
            [FromBody] UpdateUserRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var user = await _userDirectory.UpdateAsync(
                id,
                request,
                actor,
                cancellationToken);

            return Ok(user);
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPut("{id:guid}/roles")]
    public async Task<ActionResult<UserDirectoryItem>>
        ReplaceRoles(
            Guid id,
            [FromBody] ReplaceUserRolesRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var user = await _userDirectory.ReplaceRolesAsync(
                id,
                request,
                actor,
                cancellationToken);

            return Ok(user);
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPatch("{id:guid}/active")]
    public async Task<ActionResult<UserDirectoryItem>>
        SetActive(
            Guid id,
            [FromBody] SetUserActiveRequest request,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var user = await _userDirectory.SetActiveAsync(
                id,
                request,
                actor,
                cancellationToken);

            return Ok(user);
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpPost("{id:guid}/password-reset")]
    public async Task<IActionResult> ResetPassword(
        Guid id,
        [FromBody] ResetUserPasswordRequest request,
        CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            await _userDirectory.ResetPasswordAsync(
                id,
                request,
                actor,
                cancellationToken);

            return NoContent();
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpGet("{id:guid}/sessions")]
    public async Task<
        ActionResult<IReadOnlyList<UserSessionItem>>>
        GetSessions(
            Guid id,
            CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            var sessions = await _userDirectory
                .GetSessionsAsync(
                    id,
                    actor,
                    cancellationToken);

            return Ok(sessions);
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpDelete("{id:guid}/sessions/{sessionId:guid}")]
    public async Task<IActionResult> RevokeSession(
        Guid id,
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            await _userDirectory.RevokeSessionAsync(
                id,
                sessionId,
                actor,
                cancellationToken);

            return NoContent();
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    [HttpDelete("{id:guid}/sessions")]
    public async Task<IActionResult> RevokeAllSessions(
        Guid id,
        CancellationToken cancellationToken)
    {
        if (!TryGetActor(out var actor))
        {
            return Unauthorized();
        }

        try
        {
            await _userDirectory.RevokeAllSessionsAsync(
                id,
                actor,
                cancellationToken);

            return NoContent();
        }
        catch (UserManagementException exception)
        {
            return HandleError(exception);
        }
    }

    private bool TryGetActor(
        out UserManagementActor actor)
    {
        var subject = User.FindFirst(
            JwtRegisteredClaimNames.Sub)?.Value;

        if (!Guid.TryParse(subject, out var actorId))
        {
            actor = null!;

            return false;
        }

        Guid? sessionId = null;

        var sessionClaim = User.FindFirst("sid")?.Value;

        if (Guid.TryParse(sessionClaim, out var parsedSessionId))
        {
            sessionId = parsedSessionId;
        }

        actor = new UserManagementActor(
            actorId,
            sessionId);

        return true;
    }

    private ActionResult HandleError(
        UserManagementException exception)
    {
        var body = new
        {
            message = exception.Message
        };

        return exception.Kind switch
        {
            UserManagementErrorKind.NotFound =>
                NotFound(body),

            UserManagementErrorKind.Conflict =>
                Conflict(body),

            UserManagementErrorKind.ProtectedOperation =>
                Conflict(body),

            _ => BadRequest(body)
        };
    }
}
