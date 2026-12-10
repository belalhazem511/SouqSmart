using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SouqSmart.Domain.Entities;

namespace SouqSmart.Application.Features.Catalog.Governance;

/// <summary>
/// The shared fields a review approves. It is stored as `snapshot` JSON and hashed: at approval
/// the live product is re-hashed, and a mismatch means the product changed after the request
/// (contract §12, "approving a request whose snapshot differs").
/// </summary>
public sealed record ProductReviewSnapshot(
    string? NameAr,
    string? NameEn,
    string? ShortDescriptionAr,
    string? ShortDescriptionEn,
    string? DescriptionAr,
    string? DescriptionEn,
    Guid? BrandId,
    Guid CategoryId)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    /// <summary>The shared fields as they are on the product right now.</summary>
    public static ProductReviewSnapshot Of(Product product) => new(
        product.NameAr,
        product.NameEn,
        product.ShortDescriptionAr,
        product.ShortDescriptionEn,
        product.DescriptionAr,
        product.DescriptionEn,
        product.BrandId,
        product.CategoryId);

    /// <summary>Overlays the fields a PATCH actually supplied; everything else keeps the live value.</summary>
    public static ProductReviewSnapshot Merged(
        Product product,
        string? nameAr,
        string? nameEn,
        string? shortDescriptionAr,
        string? shortDescriptionEn,
        string? descriptionAr,
        string? descriptionEn,
        Guid? brandId,
        Guid? categoryId) => new(
        nameAr ?? product.NameAr,
        nameEn ?? product.NameEn,
        shortDescriptionAr ?? product.ShortDescriptionAr,
        shortDescriptionEn ?? product.ShortDescriptionEn,
        descriptionAr ?? product.DescriptionAr,
        descriptionEn ?? product.DescriptionEn,
        brandId ?? product.BrandId,
        categoryId ?? product.CategoryId);

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    /// <summary>SHA-256 of the canonical JSON. Sixteen uppercase/lowercase-stable hex chars are not enough; keep 64.</summary>
    public string Hash() => HashOf(ToJson());

    public static string HashOf(string json) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(json))).ToLowerInvariant();

    public static ProductReviewSnapshot? Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ProductReviewSnapshot>(json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>The field names where the proposal differs from the live product, for the admin queue.</summary>
    public string[] ChangedFields(Product product)
    {
        var changed = new List<string>();

        if (NameAr != product.NameAr) changed.Add("nameAr");
        if (NameEn != product.NameEn) changed.Add("nameEn");
        if (ShortDescriptionAr != product.ShortDescriptionAr) changed.Add("shortDescriptionAr");
        if (ShortDescriptionEn != product.ShortDescriptionEn) changed.Add("shortDescriptionEn");
        if (DescriptionAr != product.DescriptionAr) changed.Add("descriptionAr");
        if (DescriptionEn != product.DescriptionEn) changed.Add("descriptionEn");
        if (BrandId != product.BrandId) changed.Add("brandId");
        if (CategoryId != product.CategoryId) changed.Add("categoryId");

        return changed.ToArray();
    }

    /// <summary>Refused when the reviewer's snapshot could publish an incomplete product (INV-10).</summary>
    public bool IsBilingualComplete =>
        !string.IsNullOrWhiteSpace(NameAr)
        && !string.IsNullOrWhiteSpace(NameEn)
        && !string.IsNullOrWhiteSpace(ShortDescriptionAr)
        && !string.IsNullOrWhiteSpace(ShortDescriptionEn)
        && !string.IsNullOrWhiteSpace(DescriptionAr)
        && !string.IsNullOrWhiteSpace(DescriptionEn);
}
