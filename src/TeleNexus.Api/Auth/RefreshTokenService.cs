using System.Data;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TeleNexus.Infrastructure.Identity;
using TeleNexus.Infrastructure.Persistence;

namespace TeleNexus.Api.Auth;

public sealed class RefreshSessionGrant(
    Guid sessionId,
    Guid userId,
    string refreshToken,
    DateTime expiresAtUtc)
{
    public Guid SessionId { get; } = sessionId;

    public Guid UserId { get; } = userId;

    public string RefreshToken { get; } = refreshToken;

    public DateTime ExpiresAtUtc { get; } = expiresAtUtc;
}

public sealed class RefreshTokenService
{
    private readonly TeleNexusDbContext _dbContext;

    private static readonly TimeSpan SessionLifetime =
        TimeSpan.FromDays(7);

    public RefreshTokenService(
        TeleNexusDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    // Create a session after successful authentication.
    public async Task<RefreshSessionGrant> CreateAsync(
        ApplicationUser user,
        CancellationToken cancellationToken = default)
    {
        if (!user.IsActive ||
            string.IsNullOrWhiteSpace(user.SecurityStamp))
        {
            throw new InvalidOperationException(
                "User is not eligible for a session.");
        }

        var now = DateTime.UtcNow;

        var session = new AuthSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            SecurityStamp = user.SecurityStamp,
            CreatedAtUtc = now,
            ExpiresAtUtc = now.Add(SessionLifetime),
            RevokedAtUtc = null,
            Version = Guid.NewGuid()
        };

        _dbContext.AuthSessions.Add(session);

        var grant = AddRefreshToken(session, now);

        await _dbContext.SaveChangesAsync(cancellationToken);

        return grant;
    }

    // Validate and rotate an existing refresh token.
    public async Task<RefreshSessionGrant?> RotateAsync(
        string? refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) ||
            refreshToken.Length != 64 ||
            !refreshToken.All(Uri.IsHexDigit))
        {
            return null;
        }

        var tokenHash = HashToken(refreshToken);

        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var sessionId = await _dbContext.RefreshTokens
            .AsNoTracking()
            .Where(t => t.TokenHash == tokenHash)
            .Select(t => (Guid?)t.SessionId)
            .SingleOrDefaultAsync(cancellationToken);

        if (sessionId is null)
        {
            return null;
        }

        // Lock the session row before rotating its token.
        var session = await LockSessionAsync(
            sessionId.Value,
            cancellationToken);

        if (session is null)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        if (session.RevokedAtUtc.HasValue ||
            session.ExpiresAtUtc <= now)
        {
            return null;
        }

        var existingToken =
            await _dbContext.RefreshTokens
                .AsTracking()
                .SingleOrDefaultAsync(
                    t => t.SessionId == session.Id &&
                         t.TokenHash == tokenHash,
                    cancellationToken);

        if (existingToken is null)
        {
            return null;
        }

        // A consumed token must never be used again.
        if (existingToken.ConsumedAtUtc.HasValue)
        {
            MarkSessionRevoked(session, now);

            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        // Verify that the associated account is still valid.
        var user = await _dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(
                u => u.Id == session.UserId,
                cancellationToken);

        if (user is null ||
            !user.IsActive ||
            user.TwoFactorEnabled ||
            string.IsNullOrWhiteSpace(user.SecurityStamp) ||
            !string.Equals(
                user.SecurityStamp,
                session.SecurityStamp,
                StringComparison.Ordinal))
        {
            MarkSessionRevoked(session, now);

            await _dbContext.SaveChangesAsync(
                cancellationToken);

            await transaction.CommitAsync(
                cancellationToken);

            return null;
        }

        // Consume the old token.
        existingToken.ConsumedAtUtc = now;

        session.Version = Guid.NewGuid();

        // Generate a replacement token.
        var grant = AddRefreshToken(session, now);

        await _dbContext.SaveChangesAsync(
            cancellationToken);

        await transaction.CommitAsync(
            cancellationToken);

        return grant;
    }

    // Revoke a session belonging to the specified user.
    public async Task<bool> RevokeAsync(
        Guid userId,
        Guid sessionId,
        CancellationToken cancellationToken = default)
    {
        await using var transaction =
            await _dbContext.Database.BeginTransactionAsync(
                IsolationLevel.ReadCommitted,
                cancellationToken);

        var session = await LockSessionAsync(
            sessionId,
            cancellationToken);

        if (session is null ||
            session.UserId != userId)
        {
            return false;
        }

        if (!session.RevokedAtUtc.HasValue)
        {
            MarkSessionRevoked(
                session,
                DateTime.UtcNow);

            await _dbContext.SaveChangesAsync(
                cancellationToken);
        }

        await transaction.CommitAsync(
            cancellationToken);

        return true;
    }

    private async Task<AuthSession?> LockSessionAsync(
        Guid sessionId,
        CancellationToken cancellationToken)
    {
        IQueryable<AuthSession> sessionsQuery =
            _dbContext.AuthSessions
                .AsTracking()
                .Where(session =>
                    session.Id == sessionId);

        if (_dbContext.Database.IsNpgsql())
        {
            sessionsQuery = _dbContext.AuthSessions
                .FromSqlInterpolated(
                    $"""
                    SELECT *
                    FROM auth_sessions
                    WHERE "Id" = {sessionId}
                    FOR UPDATE
                    """)
                .AsTracking();
        }

        var sessions = await sessionsQuery
            .ToListAsync(cancellationToken);

        return sessions.SingleOrDefault();
    }

    private RefreshSessionGrant AddRefreshToken(
        AuthSession session,
        DateTime now)
    {
        var rawToken = Convert.ToHexString(
            RandomNumberGenerator.GetBytes(32));

        var tokenHash = HashToken(rawToken);

        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            SessionId = session.Id,
            TokenHash = tokenHash,
            CreatedAtUtc = now,
            ConsumedAtUtc = null
        };

        _dbContext.RefreshTokens.Add(entity);

        return new RefreshSessionGrant(
            session.Id,
            session.UserId,
            rawToken,
            session.ExpiresAtUtc);
    }

    private static string HashToken(string token)
    {
        var bytes = Encoding.ASCII.GetBytes(token);

        var hash = SHA256.HashData(bytes);

        return Convert.ToHexString(hash);
    }

    private static void MarkSessionRevoked(
        AuthSession session,
        DateTime now)
    {
        session.RevokedAtUtc = now;

        session.Version = Guid.NewGuid();
    }
}