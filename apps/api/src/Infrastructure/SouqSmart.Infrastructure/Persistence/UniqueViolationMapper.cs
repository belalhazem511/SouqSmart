using Microsoft.EntityFrameworkCore;
using Npgsql;
using SouqSmart.Domain.Exceptions;
using SouqSmart.Domain.Localization;

namespace SouqSmart.Infrastructure.Persistence;

/// <summary>
/// Turns a PostgreSQL unique violation into the documented error code (G-10).
/// The index name is the only reliable signal, so the map is explicit and fails
/// closed to `CONFLICT`.
/// </summary>
public static class UniqueViolationMapper
{
    private const string UniqueViolationSqlState = "23505";

    private static readonly Dictionary<string, string> CodesByIndex = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ix_user_accounts_email"] = ErrorCodes.EmailAlreadyRegistered,
        ["ix_user_accounts_phone"] = ErrorCodes.PhoneAlreadyRegistered,
        ["ix_sessions_token_hash"] = ErrorCodes.Conflict,
        ["ix_user_roles_user_role"] = ErrorCodes.Conflict,
        ["ix_customer_profiles_user_id"] = ErrorCodes.Conflict,
        ["ux_addresses_default_shipping"] = ErrorCodes.Conflict,
        ["ix_business_profiles_tax_number"] = ErrorCodes.Conflict,
        ["ix_companies_slug"] = ErrorCodes.Conflict,
        ["ix_companies_tax_number"] = ErrorCodes.Conflict,
        ["ix_companies_commercial_register"] = ErrorCodes.Conflict,
        ["ix_company_memberships_company_user"] = ErrorCodes.Conflict,
        ["ux_company_memberships_active_owner"] = ErrorCodes.OwnerAlreadyExists,
        ["ix_company_documents_unique_file"] = ErrorCodes.Conflict,
        ["ix_service_areas_unique"] = ErrorCodes.Conflict,
        ["ix_company_badges_unique"] = ErrorCodes.Conflict,
        ["ix_company_approval_reviews_company_revision"] = ErrorCodes.Conflict,
        ["ix_products_slug"] = ErrorCodes.Conflict,
        ["ix_brands_slug"] = ErrorCodes.Conflict,
        ["ix_categories_slug"] = ErrorCodes.Conflict,
        ["ix_attributes_code"] = ErrorCodes.Conflict,
        ["ix_attribute_values_attribute_code"] = ErrorCodes.Conflict,
        ["ix_category_attributes_category_attribute"] = ErrorCodes.Conflict,
        ["ix_product_variants_sku"] = ErrorCodes.Conflict,
        ["ix_product_variants_barcode"] = ErrorCodes.Conflict,
        ["ux_product_variants_default"] = ErrorCodes.Conflict,
        ["ux_product_media_primary"] = ErrorCodes.Conflict,
        ["ix_product_review_requests_product_revision"] = ErrorCodes.Conflict,
        ["ux_brand_requests_created_brand"] = ErrorCodes.Conflict,
        ["ux_category_requests_created_category"] = ErrorCodes.Conflict,
        ["ux_brand_requests_pending_name"] = ErrorCodes.DuplicateBrand,
        ["ux_category_requests_pending_name"] = ErrorCodes.DuplicateCategory,
        ["ix_compatibility_rules_pair_effective"] = ErrorCodes.Conflict,
        ["ux_product_compatibility_pair"] = ErrorCodes.Conflict,
        ["ux_quotation_requests_number"] = ErrorCodes.Conflict,
        ["ux_quotation_requests_accepted_offer"] = ErrorCodes.OfferAlreadyAccepted,
        ["ux_quotation_requests_converted_order"] = ErrorCodes.OfferAlreadyAccepted,
        ["ux_quotation_recipients_request_company"] = ErrorCodes.Conflict,
        ["ux_quotation_offers_request_company_version"] = ErrorCodes.ConcurrencyConflict,
        ["ux_quotation_offers_one_accepted"] = ErrorCodes.OfferAlreadyAccepted,
        ["ix_property_types_slug"] = ErrorCodes.Conflict,
        ["ix_room_types_slug"] = ErrorCodes.Conflict,
        ["ux_service_providers_user_id"] = ErrorCodes.Conflict,
        ["ux_installation_requests_number"] = ErrorCodes.Conflict,
        ["ux_installation_requests_open_item_set"] = ErrorCodes.Conflict,
        ["ux_consultation_requests_number"] = ErrorCodes.Conflict,
    };

    /// <summary>
    /// Returns the exception to throw, or <c>null</c> when the failure is not a unique
    /// violation and must keep its original behaviour.
    /// </summary>
    public static AppException? Map(DbUpdateException exception)
    {
        if (exception.InnerException is not PostgresException postgres
            || postgres.SqlState != UniqueViolationSqlState)
        {
            return null;
        }

        var constraint = postgres.ConstraintName ?? string.Empty;

        return new BusinessRuleException(
            CodesByIndex.TryGetValue(constraint, out var code) ? code : ErrorCodes.Conflict);
    }

    public static bool IsMappedConstraint(string constraintName) => CodesByIndex.ContainsKey(constraintName);
}
