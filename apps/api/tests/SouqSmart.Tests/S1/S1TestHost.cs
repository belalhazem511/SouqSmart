using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Tests.S1;

/// <summary>
/// In-memory implementation of the identity port. Behaviour matches the EF store for the
/// operations S1 uses, so HTTP tests exercise real handlers, the real authorization
/// behavior and the real middleware without a database.
/// </summary>
public sealed class InMemoryIdentityStore : IIdentityStore
{
    public List<UserAccount> Users { get; } = [];

    public List<Session> Sessions { get; } = [];

    public List<VerificationToken> Tokens { get; } = [];

    public Dictionary<(Guid UserId, string Code), Guid> RoleAssignments { get; } = [];

    public List<(string Constraint, string Code)> UniqueViolations { get; } = [];

    /// <summary>Recovery codes, hashed. The lock makes the in-memory consume act like the conditional UPDATE.</summary>
    public List<(Guid UserId, string CodeHash, DateTimeOffset CreatedAt, DateTimeOffset? ConsumedAt)> RecoveryCodes { get; } = [];

    private readonly object recoveryLock = new();

    private readonly object tokenLock = new();

    public Task<UserAccount?> FindUserByEmailAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(user => user.Email == normalizedEmail));

    public Task<UserAccount?> FindUserByIdAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Users.FirstOrDefault(user => user.Id == userId));

    public Task<bool> EmailExistsAsync(string normalizedEmail, CancellationToken cancellationToken) =>
        Task.FromResult(Users.Any(user => user.Email == normalizedEmail));

    public Task<bool> PhoneExistsAsync(string phone, CancellationToken cancellationToken) =>
        Task.FromResult(Users.Any(user => user.Phone == phone));

    public Task EnsureRoleAsync(Guid userId, string roleCode, DateTimeOffset now, CancellationToken cancellationToken)
    {
        RoleAssignments[(userId, roleCode)] = RolesSeed.IdFor(roleCode);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyCollection<string>> GetRoleCodesAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyCollection<string>>(
            RoleAssignments
                .Where(pair => pair.Key.UserId == userId)
                .Select(pair => pair.Key.Code)
                .ToArray());

    public Task<CustomerProfile?> FindCustomerProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Profiles.FirstOrDefault(profile => profile.UserId == userId));

    public Task<BusinessProfile?> FindBusinessProfileAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult<BusinessProfile?>(null);

    public List<CustomerProfile> Profiles { get; } = [];

    public Task AddUserAsync(UserAccount user, IReadOnlyCollection<string> roleCodes, CancellationToken cancellationToken)
    {
        Users.Add(user);

        foreach (var code in roleCodes)
        {
            RoleAssignments[(user.Id, code)] = RolesSeed.IdFor(code);
        }

        return Task.CompletedTask;
    }

    public Task AddCustomerProfileAsync(CustomerProfile profile, CancellationToken cancellationToken)
    {
        Profiles.Add(profile);
        return Task.CompletedTask;
    }

    public Task AddBusinessProfileAsync(BusinessProfile profile, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task<Session?> FindSessionByTokenHashAsync(string tokenHash, CancellationToken cancellationToken) =>
        Task.FromResult(Sessions.FirstOrDefault(session => session.TokenHash == tokenHash));

    public Task<Session?> FindSessionByIdAsync(Guid sessionId, CancellationToken cancellationToken) =>
        Task.FromResult(Sessions.FirstOrDefault(session => session.Id == sessionId));

    public Task<VerificationToken?> FindTokenByIdAsync(Guid tokenId, CancellationToken cancellationToken) =>
        Task.FromResult(Tokens.FirstOrDefault(token => token.Id == tokenId));

    public Task AddSessionAsync(Session session, CancellationToken cancellationToken)
    {
        Sessions.Add(session);
        return Task.CompletedTask;
    }

    public Task<int> RevokeSessionsAsync(Guid userId, string reason, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var active = Sessions.Where(session => session.UserId == userId && session.RevokedAt is null).ToArray();

        foreach (var session in active)
        {
            session.Revoke(now, reason);
        }

        return Task.FromResult(active.Length);
    }

    public Task<VerificationToken?> FindLatestTokenAsync(
        Guid userId,
        VerificationPurpose purpose,
        CancellationToken cancellationToken) =>
        Task.FromResult(Tokens
            .Where(token => token.UserId == userId && token.Purpose == purpose)
            .OrderByDescending(token => token.CreatedAt)
            .FirstOrDefault());

    public Task AddTokenAsync(VerificationToken token, CancellationToken cancellationToken)
    {
        Tokens.Add(token);
        return Task.CompletedTask;
    }

    public Task SupersedeTokensAsync(
        Guid userId,
        VerificationPurpose purpose,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        foreach (var token in Tokens.Where(token =>
                     token.UserId == userId
                     && token.Purpose == purpose
                     && token.Status == VerificationTokenStatus.Pending))
        {
            token.Supersede(now);
        }

        return Task.CompletedTask;
    }

    public Task RegisterFailedTokenAttemptAsync(Guid tokenId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        lock (tokenLock)
        {
            var token = Tokens.FirstOrDefault(candidate => candidate.Id == tokenId);
            if (token is not null && token.Status == VerificationTokenStatus.Pending)
            {
                token.RegisterFailedAttempt(now);
            }
        }

        return Task.CompletedTask;
    }

    public Task<bool> TryConsumeVerificationTokenAsync(
        Guid tokenId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (tokenLock)
        {
            var token = Tokens.FirstOrDefault(candidate => candidate.Id == tokenId);
            if (token is null || !token.IsUsable(now))
            {
                return Task.FromResult(false);
            }

            token.Consume(now);
            return Task.FromResult(true);
        }
    }

    public Task<bool> TryConsumeTwoFactorStepAsync(
        Guid userId,
        long step,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var user = Users.FirstOrDefault(candidate => candidate.Id == userId);
        return Task.FromResult(user is not null && user.TryConsumeTwoFactorStep(step, now));
    }

    public Task ReplaceRecoveryCodesAsync(
        Guid userId,
        IReadOnlyCollection<string> codeHashes,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (recoveryLock)
        {
            RecoveryCodes.RemoveAll(code => code.UserId == userId);

            foreach (var hash in codeHashes)
            {
                RecoveryCodes.Add((userId, hash, now, null));
            }
        }

        return Task.CompletedTask;
    }

    public Task<bool> TryConsumeRecoveryCodeAsync(
        Guid userId,
        string codeHash,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        lock (recoveryLock)
        {
            var index = RecoveryCodes.FindIndex(code =>
                code.UserId == userId && code.CodeHash == codeHash && code.ConsumedAt is null);

            if (index < 0)
            {
                return Task.FromResult(false);
            }

            var entry = RecoveryCodes[index];
            RecoveryCodes[index] = (entry.UserId, entry.CodeHash, entry.CreatedAt, now);

            return Task.FromResult(true);
        }
    }

    public Task<int> CountUnusedRecoveryCodesAsync(Guid userId, CancellationToken cancellationToken)
    {
        lock (recoveryLock)
        {
            return Task.FromResult(RecoveryCodes.Count(code => code.UserId == userId && code.ConsumedAt is null));
        }
    }

    public void AddAudit(AuditLog entry) => AuditEntries.Add(entry);

    public List<AuditLog> AuditEntries { get; } = [];

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Test hook: assign a role without going through the register flow.</summary>
    public void GrantRole(Guid userId, string roleCode) => RoleAssignments[(userId, roleCode)] = RolesSeed.IdFor(roleCode);

    /// <summary>Test hook: replace every role of a user (a pure Staff account has no Customer role).</summary>
    public void ReplaceRoles(Guid userId, params string[] roleCodes)
    {
        foreach (var key in RoleAssignments.Keys.Where(key => key.UserId == userId).ToArray())
        {
            RoleAssignments.Remove(key);
        }

        foreach (var code in roleCodes)
        {
            RoleAssignments[(userId, code)] = RolesSeed.IdFor(code);
        }
    }
}

public sealed class InMemoryAccountStore : IAccountStore
{
    public List<Address> Addresses { get; } = [];

    public List<Notification> Notifications { get; } = [];

    public List<AuditLog> AuditEntries { get; } = [];

    public Task<IReadOnlyList<Address>> ListAddressesAsync(Guid customerProfileId, CancellationToken cancellationToken) =>
        Task.FromResult<IReadOnlyList<Address>>(Addresses
            .Where(address => address.CustomerProfileId == customerProfileId && address.ArchivedAt is null)
            .OrderByDescending(address => address.IsDefaultShipping)
            .ToArray());

    public Task<Address?> FindAddressAsync(Guid customerProfileId, Guid addressId, CancellationToken cancellationToken) =>
        Task.FromResult(Addresses.FirstOrDefault(address =>
            address.Id == addressId
            && address.CustomerProfileId == customerProfileId
            && address.ArchivedAt is null));

    public Task AddAddressAsync(Address address, CancellationToken cancellationToken)
    {
        Addresses.Add(address);
        return Task.CompletedTask;
    }

    public Task ClearOtherDefaultsAsync(Guid customerProfileId, DateTimeOffset now, CancellationToken cancellationToken)
    {
        foreach (var address in Addresses.Where(address =>
                     address.CustomerProfileId == customerProfileId && address.IsDefaultShipping))
        {
            address.MakeDefaultShipping(now, false);
        }

        return Task.CompletedTask;
    }

    public void RemoveAddress(Address address) => Addresses.Remove(address);

    public Task<(IReadOnlyList<Notification> Items, int TotalCount)> ListNotificationsAsync(
        Guid userId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var matching = Notifications
            .Where(notification => notification.UserId == userId)
            .OrderByDescending(notification => notification.CreatedAt)
            .ToArray();

        var page = matching.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToArray();

        return Task.FromResult<(IReadOnlyList<Notification>, int)>((page, matching.Length));
    }

    public Task<int> CountUnreadNotificationsAsync(Guid userId, CancellationToken cancellationToken) =>
        Task.FromResult(Notifications.Count(notification => notification.UserId == userId && !notification.IsRead));

    public Task<Notification?> FindNotificationAsync(
        Guid userId,
        Guid notificationId,
        CancellationToken cancellationToken) =>
        Task.FromResult(Notifications.FirstOrDefault(notification =>
            notification.Id == notificationId && notification.UserId == userId));

    public void AddAudit(AuditLog entry) => AuditEntries.Add(entry);

    public Task SaveChangesAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Adapts a test `TimeProvider` to `IClock` so DI-built stores see the same fixed time.</summary>
public sealed class TimeProviderClock(TimeProvider provider) : IClock
{
    public DateTimeOffset UtcNow => provider.GetUtcNow();
}

/// <summary>Captures the issued code so a test can complete a flow. Nothing is delivered.</summary>
public sealed class CapturingCodeSender : IVerificationCodeSender
{
    public Dictionary<(string Email, VerificationPurpose Purpose), string> Codes { get; } = [];

    public Task SendAsync(string email, string code, VerificationPurpose purpose, CancellationToken cancellationToken)
    {
        Codes[(email, purpose)] = code;
        return Task.CompletedTask;
    }

    public string? CodeFor(string email, VerificationPurpose purpose) =>
        Codes.TryGetValue((email, purpose), out var code) ? code : null;
}

public sealed class TestClock : IClock
{
    // Starts at real time so session expiry is meaningful, then only advances when a test asks.
    public DateTimeOffset UtcNow { get; set; } = DateTimeOffset.UtcNow;

    public void Advance(TimeSpan delta) => UtcNow += delta;
}

/// <summary>
/// Boots the real host with in-memory ports. Configuration matches a local SPA on
/// <c>http://localhost:5173</c>, cookies without `Secure` so the test server can keep them.
/// </summary>
public class S1TestHost : WebApplicationFactory<Program>
{
    public const string SpaOrigin = "http://localhost:5173";

    public InMemoryIdentityStore Identity { get; } = new();

    public InMemoryAccountStore Accounts { get; } = new();

    public CapturingCodeSender Codes { get; } = new();

    public TestClock Clock { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Environment.SetEnvironmentVariable("DATABASE_URL", "postgresql://test:test@127.0.0.1:19999/test");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL"] = "postgresql://test:test@127.0.0.1:19999/test",
                ["Auth:CookieSecure"] = "false",
                ["Web:AllowedOrigins:0"] = SpaOrigin,
                ["Auth:SecretEncryptionKey"] = Convert.ToBase64String(new byte[32]),
                // The functional suite must never trip the limiter; dedicated tests lower these.
                ["RateLimits:Ip:Burst"] = "100000",
                ["RateLimits:Account:Burst"] = "100000",
                ["RateLimits:CatalogRead:Burst"] = "100000",
                ["RateLimits:CatalogSearch:Burst"] = "100000",
                ["RateLimits:Writes:Burst"] = "100000",
                ["RateLimits:Fallback:Burst"] = "100000",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IIdentityStore>(Identity);
            services.AddSingleton<IAccountStore>(Accounts);
            services.AddSingleton<IVerificationCodeSender>(Codes);
            services.AddSingleton<IClock>(Clock);
            services.AddSingleton<ISessionTokenService, SessionTokenService>();
            services.AddSingleton<IPasswordHasher, Pbkdf2PasswordHasher>();
        });
    }

    /// <summary>A client that keeps cookies and, by default, sends the configured SPA Origin.</summary>
    public HttpClient CreateBrowser(bool withOrigin = true)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = true });

        if (withOrigin)
        {
            client.DefaultRequestHeaders.Add("Origin", SpaOrigin);
        }

        return client;
    }

    /// <summary>RFC 6238 code for the step that contains <paramref name="at"/>, computed independently of the service.</summary>
    public static string TotpCode(string base32Secret, DateTimeOffset at)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var bytes = new List<byte>();
        var buffer = 0;
        var bits = 0;

        foreach (var character in base32Secret)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(character);
            bits += 5;

            if (bits >= 8)
            {
                bytes.Add((byte)((buffer >> (bits - 8)) & 0xFF));
                bits -= 8;
            }
        }

        var counterBytes = new byte[8];
        System.Buffers.Binary.BinaryPrimitives.WriteInt64BigEndian(counterBytes, at.ToUnixTimeSeconds() / 30);

        using var hmac = new System.Security.Cryptography.HMACSHA1([.. bytes]);
        var hash = hmac.ComputeHash(counterBytes);
        var offset = hash[^1] & 0x0F;
        var binary = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];

        return (binary % 1_000_000).ToString("D6", System.Globalization.CultureInfo.InvariantCulture);
    }

    public static async Task<HttpResponseMessage> PostAsJsonAsync<T>(HttpClient client, string url, T body, string? csrf = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(body),
        };

        if (csrf is not null)
        {
            request.Headers.Add("X-CSRF-TOKEN", csrf);
        }

        return await client.SendAsync(request);
    }
}
