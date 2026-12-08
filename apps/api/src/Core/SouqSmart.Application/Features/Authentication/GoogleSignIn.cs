using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Authentication;

/// <summary>
/// `POST /auth/google`. Google token verification needs the provider client id (OD-37) and
/// a JWT verifier that S1 does not carry. Until that configuration exists the route answers
/// `400 OAUTH_NOT_CONFIGURED` instead of pretending to sign in.
/// </summary>
public sealed record GoogleSignInCommand(string IdToken) : IAnonymousRequest, IRequest<AuthOutcome>;

public sealed class GoogleSignInValidator : AbstractValidator<GoogleSignInCommand>
{
    public GoogleSignInValidator() => RuleFor(x => x.IdToken).NotEmpty().MaximumLength(4096);
}

public sealed class GoogleSignInHandler(IOAuthProviderStatus providerStatus)
    : IRequestHandler<GoogleSignInCommand, AuthOutcome>
{
    public Task<AuthOutcome> Handle(GoogleSignInCommand request, CancellationToken cancellationToken)
    {
        if (!providerStatus.IsGoogleConfigured)
        {
            throw new BusinessRuleException(ErrorCodes.OAuthNotConfigured);
        }

        // Reached only when an operator turns the provider on; the verifier lands with that work.
        throw new BusinessRuleException(ErrorCodes.OAuthNotConfigured);
    }
}

/// <summary>Tells the handler whether the Google provider is configured for this deployment.</summary>
public interface IOAuthProviderStatus
{
    bool IsGoogleConfigured { get; }
}
