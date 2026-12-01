using System.Collections.Concurrent;
using System.Security.Cryptography;

namespace WebAPIs.Services.Auth;

// * A signed-in session kept in memory
public class UserSession
{
    public string SessionId { get; set; } = "";

    public int UserId { get; set; }

    public int? ActiveUserRoleId { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime LastSeenAtUtc { get; set; }
}

// * In-memory session store (registered as a singleton)
// ? Sessions live only in this process: logout removes one, and an API restart removes all of them.
public class SessionStore
{
    private readonly ConcurrentDictionary<string, UserSession> _sessions = new ConcurrentDictionary<string, UserSession>();
    private readonly TimeSpan _idleTimeout;

    public SessionStore(IConfiguration configuration)
    {
        int idleMinutes = configuration.GetValue<int>("Session:IdleTimeoutMinutes", 480);
        if (idleMinutes <= 0)
        {
            idleMinutes = 480;
        }

        _idleTimeout = TimeSpan.FromMinutes(idleMinutes);
    }

    public TimeSpan IdleTimeout => _idleTimeout;

    // * Create a new session with a random, unguessable ID
    public UserSession CreateSession(int userId, int? activeUserRoleId)
    {
        RemoveExpiredSessions();

        // ! 32 random bytes from a cryptographic generator; never derived from user data
        byte[] randomBytes = RandomNumberGenerator.GetBytes(32);
        string sessionId = Convert.ToHexString(randomBytes);

        DateTime now = DateTime.UtcNow;
        UserSession session = new UserSession
        {
            SessionId = sessionId,
            UserId = userId,
            ActiveUserRoleId = activeUserRoleId,
            CreatedAtUtc = now,
            LastSeenAtUtc = now
        };

        _sessions[sessionId] = session;
        return session;
    }

    // * Return the session if it exists and has not been idle too long; refresh its last-seen time
    public UserSession? GetActiveSession(string sessionId)
    {
        if (!_sessions.TryGetValue(sessionId, out UserSession? session))
        {
            return null;
        }

        DateTime now = DateTime.UtcNow;
        if (now - session.LastSeenAtUtc > _idleTimeout)
        {
            _sessions.TryRemove(sessionId, out _);
            return null;
        }

        session.LastSeenAtUtc = now;
        return session;
    }

    public void SetActiveRole(string sessionId, int userRoleId)
    {
        if (_sessions.TryGetValue(sessionId, out UserSession? session))
        {
            session.ActiveUserRoleId = userRoleId;
        }
    }

    public bool RemoveSession(string sessionId)
    {
        return _sessions.TryRemove(sessionId, out _);
    }

    // * End every session of a user, for example when the account is deactivated
    public void RemoveSessionsForUser(int userId)
    {
        foreach (KeyValuePair<string, UserSession> entry in _sessions)
        {
            if (entry.Value.UserId == userId)
            {
                _sessions.TryRemove(entry.Key, out _);
            }
        }
    }

    private void RemoveExpiredSessions()
    {
        DateTime now = DateTime.UtcNow;
        foreach (KeyValuePair<string, UserSession> entry in _sessions)
        {
            if (now - entry.Value.LastSeenAtUtc > _idleTimeout)
            {
                _sessions.TryRemove(entry.Key, out _);
            }
        }
    }
}
