using System.Net;
using System.Net.Http.Json;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Entities;
using SouqSmart.Domain.Enums;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>
/// `POST /compatibility/check`: a missing rule is `Unknown` (INV-18), `Conditional` carries both
/// condition texts, and a rule outside its effective window is not an answer.
/// </summary>
public sealed class CompatibilityTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public CompatibilityTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task A_pair_without_a_published_rule_is_Unknown_with_no_conditions()
    {
        var phones = _host.SeedCategory($"phones-compat-{Guid.NewGuid():N}"[..30], "Phones compat");
        var source = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Check source", "CHK-SRC");
        var target = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Check target", "CHK-TGT");

        var response = await _host.CreateBrowser(withOrigin: false).PostAsJsonAsync(
            "/api/v1/compatibility/check",
            new { sourceProductId = source.Id, targetProductId = target.Id });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await S4TestSupport.ReadAsync<CompatibilityResultDto>(response);

        body.Result.Should().Be("Unknown");
        body.Conditions.Should().BeEmpty();
        body.Evidence.Should().BeNull();
    }

    [Fact]
    public async Task A_published_conditional_rule_is_answered_with_both_condition_texts()
    {
        var phones = _host.SeedCategory($"phones-rule-{Guid.NewGuid():N}"[..30], "Phones rule");
        var source = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Rule source", "RULE-SRC");
        var target = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Rule target", "RULE-TGT");

        var rule = CompatibilityRule.Draft(
            source.Id,
            target.Id,
            CompatibilityResult.Conditional,
            "يتطلب محول 20 أمبير",
            "Needs a 20 A adapter",
            CompatibilityEvidenceType.ManufacturerSpec,
            "https://example.invalid/spec",
            null,
            _host.Now.AddDays(-1),
            null,
            null,
            _host.Now.AddDays(-2));

        rule.Publish(Guid.NewGuid(), _host.Now.AddDays(-2));
        _host.Governance.Rules.Add(rule);

        var response = await _host.CreateBrowser(withOrigin: false).PostAsJsonAsync(
            "/api/v1/compatibility/check",
            new { sourceProductId = source.Id, targetProductId = target.Id });

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await S4TestSupport.ReadAsync<CompatibilityResultDto>(response);

        body.Result.Should().Be("Conditional");
        body.Conditions.Should().ContainSingle();
        body.Conditions[0].En.Should().Be("Needs a 20 A adapter");
        body.Evidence!.Type.Should().Be("ManufacturerSpec");
        body.RuleId.Should().Be(rule.Id);
    }

    [Fact]
    public async Task An_expired_rule_is_no_longer_an_answer()
    {
        var phones = _host.SeedCategory($"phones-expired-{Guid.NewGuid():N}"[..30], "Phones expired");
        var source = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Expired source", "EXP-SRC");
        var target = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Expired target", "EXP-TGT");

        var rule = CompatibilityRule.Draft(
            source.Id,
            target.Id,
            CompatibilityResult.Compatible,
            null,
            null,
            CompatibilityEvidenceType.TestReport,
            "LAB-1",
            null,
            _host.Now.AddDays(-10),
            _host.Now.AddDays(-1),
            null,
            _host.Now.AddDays(-11));

        rule.Publish(Guid.NewGuid(), _host.Now.AddDays(-11));
        _host.Governance.Rules.Add(rule);

        var response = await _host.CreateBrowser(withOrigin: false).PostAsJsonAsync(
            "/api/v1/compatibility/check",
            new { sourceProductId = source.Id, targetProductId = target.Id });

        (await S4TestSupport.ReadAsync<CompatibilityResultDto>(response)).Result.Should().Be("Unknown");
    }

    [Fact]
    public async Task A_product_against_itself_or_an_unknown_product_is_refused()
    {
        var phones = _host.SeedCategory($"phones-self-{Guid.NewGuid():N}"[..30], "Phones self");
        var product = _host.SeedCompanyProduct(Guid.NewGuid(), phones.Id, "Self phone", "SELF");

        var anonymous = _host.CreateBrowser(withOrigin: false);

        var same = await anonymous.PostAsJsonAsync(
            "/api/v1/compatibility/check",
            new { sourceProductId = product.Id, targetProductId = product.Id });

        same.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(same)).Code.Should().Be(ErrorCodes.ValidationError);

        var missing = await anonymous.PostAsJsonAsync(
            "/api/v1/compatibility/check",
            new { sourceProductId = product.Id, targetProductId = Guid.NewGuid() });

        missing.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
