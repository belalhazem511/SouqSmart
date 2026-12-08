using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SouqSmart.API.Security;
using SouqSmart.Application.Features.Authentication;

namespace SouqSmart.API.Controllers;

/// <summary>The 10 authentication routes of S1. Session cookies are written here, never in a handler.</summary>
[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(IMediator mediator) : ControllerBase
{
    [HttpPost("register")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status201Created)]
    public async Task<ActionResult<AuthResultDto>> Register(RegisterUserCommand command, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(command, cancellationToken);

        // No session before the email is verified: `links.verifyEmail` tells the client why.
        return StatusCode(StatusCodes.Status201Created, outcome.Body);
    }

    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(AuthResultDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<AuthResultDto>> Login(LoginRequest request, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new LoginCommand(
                request.Email,
                request.Password,
                request.RequestedMode,
                ClientFingerprint.IpHash(HttpContext),
                ClientFingerprint.UserAgent(HttpContext)),
            cancellationToken);

        return Ok(WithSession(outcome));
    }

    [HttpPost("google")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResultDto>> Google(GoogleRequest request, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(new GoogleSignInCommand(request.IdToken), cancellationToken);

        return Ok(WithSession(outcome));
    }

    [HttpPost("verify-email")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResultDto>> VerifyEmail(VerifyEmailRequest request, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new VerifyEmailCommand(request.Email, request.Code,
                ClientFingerprint.IpHash(HttpContext), ClientFingerprint.UserAgent(HttpContext)),
            cancellationToken);

        return Ok(WithSession(outcome));
    }

    [HttpPost("resend-code")]
    [AllowAnonymous]
    public async Task<IActionResult> ResendCode(ResendCodeRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new ResendVerificationCodeCommand(request.Email), cancellationToken);
        return Accepted();
    }

    [HttpPost("forgot-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new ForgotPasswordCommand(request.Email), cancellationToken);
        return Accepted();
    }

    [HttpPost("reset-password")]
    [AllowAnonymous]
    public async Task<IActionResult> ResetPassword(ResetPasswordRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new ResetPasswordCommand(request.Email, request.Code, request.NewPassword), cancellationToken);
        return NoContent();
    }

    /// <summary>PA-08 minimum: start enrolment for the caller's own account.</summary>
    [HttpPost("2fa/setup")]
    [Authorize]
    [ProducesResponseType(typeof(TwoFactorSetupDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<TwoFactorSetupDto>> StartTwoFactorSetup(CancellationToken cancellationToken) =>
        Ok(await mediator.Send(new StartTwoFactorSetupCommand(), cancellationToken));

    /// <summary>PA-09 minimum: confirm the first code and enable 2FA.</summary>
    [HttpPost("2fa/enable")]
    [Authorize]
    public async Task<IActionResult> EnableTwoFactor(EnableTwoFactorRequest request, CancellationToken cancellationToken)
    {
        await mediator.Send(new EnableTwoFactorCommand(request.Code), cancellationToken);
        AuthCookies.Clear(HttpContext);

        return NoContent();
    }

    [HttpPost("verify-2fa")]
    [AllowAnonymous]
    public async Task<ActionResult<AuthResultDto>> VerifyTwoFactor(VerifyTwoFactorRequest request, CancellationToken cancellationToken)
    {
        var outcome = await mediator.Send(
            new VerifyTwoFactorCommand(request.ChallengeId, request.Code,
                ClientFingerprint.IpHash(HttpContext), ClientFingerprint.UserAgent(HttpContext)),
            cancellationToken);

        return Ok(WithSession(outcome));
    }

    [HttpPost("logout")]
    [Authorize]
    public async Task<IActionResult> Logout(LogoutRequest? request, CancellationToken cancellationToken)
    {
        await mediator.Send(new LogoutCommand(request?.AllDevices ?? false), cancellationToken);
        AuthCookies.Clear(HttpContext);

        return NoContent();
    }

    [HttpGet("me")]
    [Authorize]
    [ProducesResponseType(typeof(IdentityDto), StatusCodes.Status200OK)]
    public async Task<ActionResult<IdentityDto>> Me(CancellationToken cancellationToken)
    {
        Response.Headers.CacheControl = "no-store";

        return Ok(await mediator.Send(new GetCurrentIdentityQuery(), cancellationToken));
    }

    private AuthResultDto WithSession(AuthOutcome outcome)
    {
        if (outcome.SessionToken is not null && outcome.Body.Session is not null)
        {
            AuthCookies.WriteSession(HttpContext, outcome.SessionToken, outcome.Body.Session.ExpiresAt);
        }

        return outcome.Body;
    }
}

public sealed record LoginRequest(string Email, string Password, string? RequestedMode);

public sealed record GoogleRequest(string IdToken);

public sealed record VerifyEmailRequest(string Email, string Code);

public sealed record ResendCodeRequest(string Email, string? Purpose);

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Code, string NewPassword);

public sealed record VerifyTwoFactorRequest(Guid ChallengeId, string Code);

public sealed record EnableTwoFactorRequest(string Code);

public sealed record LogoutRequest(bool? AllDevices);
