using FluentValidation;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Validation;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>Fixed audit values for the one-time operator bootstrap. Never contains data.</summary>
public static class AdminBootstrapAudit
{
    public const string ActorRole = "system:admin-bootstrap";

    public const string Action = "AdminBootstrapped";

    public const string Data = "{\"emailVerified\":true,\"emailVerification\":\"operator-mailbox\"}";
}

public sealed record AdminBootstrapInput(string Email, string Password);

public sealed class AdminBootstrapInputValidator : AbstractValidator<AdminBootstrapInput>
{
    public AdminBootstrapInputValidator()
    {
        RuleFor(x => x.Email)
            .NotEmpty().WithMessage("An email is required in SOUQ_ADMIN_EMAIL.")
            .EmailAddress().WithMessage("A valid email is required in SOUQ_ADMIN_EMAIL.")
            .MaximumLength(320).WithMessage("The email is too long.");

        RuleFor(x => x.Password).MustMeetPasswordPolicy();
    }
}

public static class AdminBootstrapValidation
{
    /// <summary>Fixed messages only; a validation message never repeats an input value.</summary>
    public static IReadOnlyList<string> Validate(string? email, string? password)
    {
        var result = new AdminBootstrapInputValidator().Validate(new AdminBootstrapInput(email ?? string.Empty, password ?? string.Empty));
        return result.Errors.Select(error => error.ErrorMessage).ToArray();
    }
}

public enum AdminBootstrapOutcome
{
    Created,
    RefusedAdminExists,
    RefusedEmailExists,
}

public sealed record AdminBootstrapResult(AdminBootstrapOutcome Outcome, Guid? UserId);

public interface IAdminBootstrapStore
{
    /// <summary>
    /// One transaction with a transaction-scoped advisory lock. Refuses when any account already
    /// holds a privileged role or when the normalised email exists; otherwise creates the Admin
    /// account (verified email, no 2FA secret) and its audit row together.
    /// </summary>
    Task<AdminBootstrapResult> TryCreateFirstAdminAsync(
        string normalizedEmail,
        string passwordHash,
        CancellationToken cancellationToken);
}

/// <summary>Operator-only use case: hash through the application's hasher, then persist once.</summary>
public sealed class AdminBootstrapService(IAdminBootstrapStore store, IPasswordHasher passwordHasher)
{
    public Task<AdminBootstrapResult> BootstrapAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        var normalizedEmail = UserAccount.NormalizeEmail(email);
        var passwordHash = passwordHasher.Hash(password);
        return store.TryCreateFirstAdminAsync(normalizedEmail, passwordHash, cancellationToken);
    }
}
