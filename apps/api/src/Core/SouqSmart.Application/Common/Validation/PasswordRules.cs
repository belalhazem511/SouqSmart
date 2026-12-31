using FluentValidation;

namespace SouqSmart.Application.Common.Validation;

/// <summary>
/// The one registration password policy. `POST /auth/register` and the operator bootstrap tool
/// use this extension, so the rules and messages cannot drift apart.
/// </summary>
public static class PasswordRules
{
    public const int MinimumLength = 8;

    public const int MaximumLength = 128;

    public static IRuleBuilderOptions<T, string> MustMeetPasswordPolicy<T>(this IRuleBuilder<T, string> rule) =>
        rule.NotEmpty()
            .MinimumLength(MinimumLength).WithMessage("Password must be at least 8 characters.")
            .MaximumLength(MaximumLength);
}
