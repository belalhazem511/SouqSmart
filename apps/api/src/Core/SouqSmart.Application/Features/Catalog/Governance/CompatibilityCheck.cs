using FluentValidation;
using MediatR;
using SouqSmart.Application.Common.Abstractions;
using SouqSmart.Application.Common.Authorization;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>
/// `POST /compatibility/check`. A missing rule is `200 Unknown`, never a guess and never a `404`
/// (INV-18, OD-06): this is the one route where a wrong default is a liability.
/// </summary>
public sealed record CheckCompatibilityQuery(
    Guid SourceProductId,
    Guid TargetProductId) : IAnonymousRequest, IRequest<CompatibilityResultDto>;

public sealed class CheckCompatibilityValidator : AbstractValidator<CheckCompatibilityQuery>
{
    public CheckCompatibilityValidator()
    {
        RuleFor(x => x.SourceProductId).NotEmpty();
        RuleFor(x => x.TargetProductId).NotEmpty();
        RuleFor(x => x.TargetProductId).NotEqual(x => x.SourceProductId)
            .WithMessage("a product cannot be checked against itself.");
    }
}

public sealed class CheckCompatibilityHandler(
    ICatalogStore catalog,
    ICatalogGovernanceStore store,
    IClock clock) : IRequestHandler<CheckCompatibilityQuery, CompatibilityResultDto>
{
    public async Task<CompatibilityResultDto> Handle(
        CheckCompatibilityQuery request,
        CancellationToken cancellationToken)
    {
        if (request.SourceProductId == request.TargetProductId)
        {
            throw new BusinessRuleException(ErrorCodes.ValidationError);
        }

        var products = await catalog.FindPublishedProductsAsync(
            [request.SourceProductId, request.TargetProductId],
            cancellationToken);

        if (products.Count != 2)
        {
            throw new NotFoundException();
        }

        var rule = await store.FindPublishedRuleAsync(
            request.SourceProductId,
            request.TargetProductId,
            clock.UtcNow,
            cancellationToken);

        if (rule is null)
        {
            return new CompatibilityResultDto("Unknown", [], Evidence: null, RuleId: null);
        }

        var conditions = rule.Result == CompatibilityResult.Conditional
                         && !string.IsNullOrWhiteSpace(rule.ConditionTextAr)
                         && !string.IsNullOrWhiteSpace(rule.ConditionTextEn)
            ? new[] { new CompatibilityConditionDto(rule.ConditionTextAr!, rule.ConditionTextEn!) }
            : [];

        return new CompatibilityResultDto(
            rule.Result.ToString(),
            conditions,
            new CompatibilityEvidenceDto(
                rule.EvidenceType.ToString(),
                rule.EvidenceReference,
                rule.VerifiedAt,
                rule.VerifiedBy),
            rule.Id);
    }
}
