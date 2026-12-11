using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Configuration;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Features.Authentication;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Security;
using SouqSmart.Infrastructure.Persistence;
using SouqSmart.Infrastructure.Security;

namespace SouqSmart.Tests.S1;

/// <summary>Unit tests for the S1 security primitives and the persistence model.</summary>
public sealed class SecurityPrimitiveTests
{
    private static IConfiguration Configuration(string? key = null) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Auth:SecretEncryptionKey"] = key ?? Convert.ToBase64String(new byte[32]),
            })
            .Build();

    [Fact]
    public void Password_hash_is_salted_and_verifies_only_the_right_password()
    {
        var hasher = new Pbkdf2PasswordHasher();

        var first = hasher.Hash("a long enough password");
        var second = hasher.Hash("a long enough password");

        first.Should().NotBe(second, "each hash uses a fresh salt");
        hasher.Verify(first, "a long enough password").Should().BeTrue();
        hasher.Verify(first, "a long enough password!").Should().BeFalse();
    }

    [Fact]
    public void Password_hash_rejects_a_malformed_stored_value()
    {
        new Pbkdf2PasswordHasher().Verify("not-a-hash", "anything").Should().BeFalse();
    }

    [Fact]
    public void Totp_matches_the_rfc6238_vector()
    {
        // RFC 6238 appendix B, SHA-1, secret "12345678901234567890", T = 59 s.
        var service = new TotpService();
        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";
        var time = DateTimeOffset.FromUnixTimeSeconds(59);

        service.Verify(secret, "287082", time).Should().BeTrue();
        service.Verify(secret, "287083", time).Should().BeFalse();
    }

    [Fact]
    public void Totp_accepts_one_step_of_drift_only()
    {
        var service = new TotpService();
        var secret = "GEZDGNBVGY3TQOJQGEZDGNBVGY3TQOJQ";

        // The code of the step that ends at 59 is still accepted one step later (t = 89),
        // but not four steps later (t = 149).
        service.Verify(secret, "287082", DateTimeOffset.FromUnixTimeSeconds(89)).Should().BeTrue();
        service.Verify(secret, "287082", DateTimeOffset.FromUnixTimeSeconds(149)).Should().BeFalse();
    }

    [Fact]
    public void Session_tokens_are_opaque_and_only_the_hash_is_stable()
    {
        var service = new SessionTokenService();
        var token = service.CreateSessionToken();

        token.Length.Should().BeGreaterThan(30);
        service.HashSessionToken(token).Should().Be(service.HashSessionToken(token));
        service.HashSessionToken(token).Should().HaveLength(64);
        service.HashSessionToken(token).Should().NotBe(token);
    }

    [Fact]
    public void Verification_codes_are_hashed_per_user()
    {
        var service = new SessionTokenService();
        var first = Guid.CreateVersion7();
        var second = Guid.CreateVersion7();

        service.CreateVerificationCode().Should().HaveLength(6);
        service.HashVerificationCode(first, "123456")
            .Should().NotBe(service.HashVerificationCode(second, "123456"));
    }

    [Fact]
    public void Secret_protector_round_trips_and_rejects_tampering()
    {
        var protector = new AesGcmSecretProtector(Configuration());
        var protectedValue = protector.Protect("JBSWY3DPEHPK3PXP");

        protectedValue.Should().NotContain("JBSWY3DPEHPK3PXP");
        protector.Unprotect(protectedValue).Should().Be("JBSWY3DPEHPK3PXP");

        var tampered = protectedValue[..^4] + "AAAA";
        var act = () => protector.Unprotect(tampered);
        act.Should().Throw<System.Security.Cryptography.CryptographicException>();
    }

    [Fact]
    public void Secret_protector_requires_a_32_byte_key()
    {
        var act = () => new AesGcmSecretProtector(Configuration());
        act.Should().NotThrow();

        var shortKey = () => new AesGcmSecretProtector(Configuration(Convert.ToBase64String(new byte[16])));
        shortKey.Should().Throw<InvalidOperationException>();

        var missing = () => new AesGcmSecretProtector(new ConfigurationBuilder().Build());
        missing.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Staff_role_grants_no_admin_permission_but_customer_role_does_not_grant_vendor_switch()
    {
        Permissions.ForRoles([RoleCodes.Staff])
            .Should().NotContain(permission => permission.StartsWith("admin.", StringComparison.Ordinal));

        Permissions.ForRoles([RoleCodes.Customer]).Should().NotContain(Permissions.AccountSwitchVendor);
        Permissions.ForRoles([RoleCodes.Admin]).Should().Contain(Permissions.AccountSwitchVendor);
        Permissions.ForRoles(["UnknownRole"]).Should().BeEmpty();
    }

    [Fact]
    public void Unique_violation_map_covers_the_s1_constraints()
    {
        UniqueViolationMapper.IsMappedConstraint("ix_user_accounts_email").Should().BeTrue();
        UniqueViolationMapper.IsMappedConstraint("ix_user_accounts_phone").Should().BeTrue();
        UniqueViolationMapper.IsMappedConstraint("some_other_index").Should().BeFalse();
    }

    [Fact]
    public void Verification_token_locks_after_five_failed_attempts()
    {
        var now = DateTimeOffset.UtcNow;
        var token = Domain.Entities.VerificationToken.Issue(
            Guid.CreateVersion7(), VerificationPurpose.EmailVerification, "hash", now, TimeSpan.FromHours(1));

        for (var attempt = 0; attempt < 4; attempt++)
        {
            token.RegisterFailedAttempt(now);
        }

        token.IsUsable(now).Should().BeTrue();

        token.RegisterFailedAttempt(now);
        token.IsUsable(now).Should().BeFalse("the fifth failure invalidates the token");
    }

    [Fact]
    public void Account_lockout_starts_after_five_failures_and_expires()
    {
        var now = DateTimeOffset.UtcNow;
        var user = Domain.Entities.UserAccount.Register(
            "lock@example.com", "hash", "Lock", "Out", AccountType.Individual, "en", now);

        for (var attempt = 0; attempt < 4; attempt++)
        {
            user.RecordFailedLogin(now, 5, TimeSpan.FromMinutes(15));
        }

        user.IsLockedOut(now).Should().BeFalse();

        user.RecordFailedLogin(now, 5, TimeSpan.FromMinutes(15));
        user.IsLockedOut(now).Should().BeTrue();
        user.IsLockedOut(now.AddMinutes(16)).Should().BeFalse();
    }

    [Fact]
    public void Session_is_inactive_after_expiry_and_revocation()
    {
        var now = DateTimeOffset.UtcNow;
        var session = Domain.Entities.Session.Start(
            Guid.CreateVersion7(), "hash", RoleCodes.Customer, now, TimeSpan.FromMinutes(5), null, null);

        session.IsActive(now.AddMinutes(4)).Should().BeTrue();
        session.IsActive(now.AddMinutes(6)).Should().BeFalse();

        session.Revoke(now, Domain.Entities.Session.RevokedByLogout);
        session.IsActive(now).Should().BeFalse();
    }
}
