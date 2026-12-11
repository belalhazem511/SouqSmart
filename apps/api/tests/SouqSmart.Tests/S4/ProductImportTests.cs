using System.Net;
using SouqSmart.Application.Features.Catalog.Governance;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Tests.S4;

/// <summary>
/// Import: the row cap comes from configuration, a preview writes no product, and a confirm is
/// idempotent per job. A cross-company job id is `404`, never another company's import.
/// </summary>
public sealed class ProductImportTests : IClassFixture<S4TestHost>
{
    private readonly S4TestHost _host;

    public ProductImportTests(S4TestHost host) => _host = host;

    [Fact]
    public async Task More_rows_than_the_configured_cap_is_413()
    {
        var (client, csrf, _, ownerId) = await S4TestSupport.VendorAsync(_host, "import-cap@example.com");
        var phones = _host.SeedCategory($"phones-cap-{Guid.NewGuid():N}"[..30], "Phones cap");
        var file = _host.SeedOwnedFile(ownerId, "ProductImport");

        _host.Settings.ImportMaxRows = 2;

        var response = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/preview",
            S4TestSupport.ImportBody(
                file.Id,
                S4TestSupport.ImportRow(phones.Id, 1, "Cap one", "CAP-1"),
                S4TestSupport.ImportRow(phones.Id, 2, "Cap two", "CAP-2"),
                S4TestSupport.ImportRow(phones.Id, 3, "Cap three", "CAP-3")),
            csrf);

        response.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);
        (await S4TestSupport.ErrorOf(response)).Code.Should().Be(ErrorCodes.PayloadTooLarge);
    }

    [Fact]
    public async Task Confirm_applies_the_valid_rows_once_and_a_second_confirm_is_a_no_op()
    {
        var (client, csrf, company, ownerId) = await S4TestSupport.VendorAsync(_host, "import-apply@example.com");
        var phones = _host.SeedCategory($"phones-apply-{Guid.NewGuid():N}"[..30], "Phones apply");
        var file = _host.SeedOwnedFile(ownerId, "ProductImport");

        _host.Settings.ImportMaxRows = 10;
        var before = _host.Catalog.Products.Count(product => product.SubmittedByCompanyId == company.Id);

        var preview = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/preview",
            S4TestSupport.ImportBody(
                file.Id,
                S4TestSupport.ImportRow(phones.Id, 1, "Import one", "IMP-1"),
                S4TestSupport.ImportRow(phones.Id, 2, "Import two", "IMP-2")),
            csrf);

        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var previewBody = await S4TestSupport.ReadAsync<ImportPreviewDto>(preview);
        previewBody.ValidRows.Should().Be(2);
        previewBody.InvalidRows.Should().Be(0);
        previewBody.Status.Should().Be("Validated");

        // A preview never writes a product.
        _host.Catalog.Products.Count(product => product.SubmittedByCompanyId == company.Id).Should().Be(before);

        var first = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/confirm",
            new { jobId = previewBody.JobId, submitForReview = true },
            csrf);

        first.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var firstBody = await S4TestSupport.ReadAsync<ImportJobDto>(first);
        firstBody.AppliedRows.Should().Be(2);
        firstBody.FailedRows.Should().Be(0);

        var second = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/confirm",
            new { jobId = previewBody.JobId, submitForReview = true },
            csrf);

        second.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var secondBody = await S4TestSupport.ReadAsync<ImportJobDto>(second);
        secondBody.AppliedRows.Should().Be(firstBody.AppliedRows);

        var after = _host.Catalog.Products.Count(product => product.SubmittedByCompanyId == company.Id);
        after.Should().Be(before + 2, "the second confirm must not import the file again");
    }

    [Fact]
    public async Task An_invalid_row_blocks_confirm_and_creates_nothing()
    {
        var (client, csrf, company, ownerId) = await S4TestSupport.VendorAsync(_host, "import-invalid@example.com");
        var phones = _host.SeedCategory($"phones-invalid-{Guid.NewGuid():N}"[..30], "Phones invalid");
        var file = _host.SeedOwnedFile(ownerId, "ProductImport");

        _host.Settings.ImportMaxRows = 10;
        var before = _host.Catalog.Products.Count(product => product.SubmittedByCompanyId == company.Id);

        var preview = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/preview",
            S4TestSupport.ImportBody(
                file.Id,
                new
                {
                    row = 1,
                    nameAr = (string?)null,
                    nameEn = (string?)null,
                    categoryId = phones.Id,
                    sku = (string?)null,
                }),
            csrf);

        preview.StatusCode.Should().Be(HttpStatusCode.OK);
        var body = await S4TestSupport.ReadAsync<ImportPreviewDto>(preview);
        body.Status.Should().Be("Invalid");
        body.InvalidRows.Should().BeGreaterThan(0);
        body.Errors.Should().Contain(error => error.Column == "nameEn");

        var confirm = await S4TestSupport.PostAsync(
            client,
            "/api/v1/vendor/products/import/confirm",
            new { jobId = body.JobId },
            csrf);

        confirm.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await S4TestSupport.ErrorOf(confirm)).Code.Should().Be(ErrorCodes.ImportValidationFailed);
        _host.Catalog.Products.Count(product => product.SubmittedByCompanyId == company.Id).Should().Be(before);
    }

    [Fact]
    public async Task A_job_or_file_of_another_company_is_not_reachable()
    {
        var (vendorA, csrfA, _, ownerIdA) = await S4TestSupport.VendorAsync(_host, "import-a@example.com");
        var (_, _, _, ownerIdB) = await S4TestSupport.VendorAsync(_host, "import-b@example.com");

        var phones = _host.SeedCategory($"phones-jobs-{Guid.NewGuid():N}"[..30], "Phones jobs");
        var fileA = _host.SeedOwnedFile(ownerIdA, "ProductImport");
        var fileB = _host.SeedOwnedFile(ownerIdB, "ProductImport");

        _host.Settings.ImportMaxRows = 10;

        var preview = await S4TestSupport.PostAsync(
            vendorA,
            "/api/v1/vendor/products/import/preview",
            S4TestSupport.ImportBody(fileA.Id, S4TestSupport.ImportRow(phones.Id, 1, "Mine import", "MINE-IMP")),
            csrfA);

        var job = await S4TestSupport.ReadAsync<ImportPreviewDto>(preview);

        // Confirming a job id that belongs to another company is a 404, not a cross-company import.
        var (vendorB, csrfB, _, _) = await S4TestSupport.VendorAsync(_host, "import-b2@example.com");
        var foreignConfirm = await S4TestSupport.PostAsync(
            vendorB, "/api/v1/vendor/products/import/confirm", new { jobId = job.JobId }, csrfB);

        foreignConfirm.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // A file asset owned by another user fails the ownership check.
        var foreignFile = await S4TestSupport.PostAsync(
            vendorA,
            "/api/v1/vendor/products/import/preview",
            S4TestSupport.ImportBody(fileB.Id, S4TestSupport.ImportRow(phones.Id, 1, "Not mine", "NOT-MINE")),
            csrfA);

        foreignFile.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await S4TestSupport.ErrorOf(foreignFile)).Code.Should().Be(ErrorCodes.ValidationError);
    }
}
