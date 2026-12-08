using SouqSmart.Domain.Exceptions;

namespace SouqSmart.Domain.Entities;

/// <summary>
/// Shipping/billing address of a customer. Phase 1 allows a company owner too
/// (`CompanyId`); that column arrives in S2 with the `companies` table, so S1 keeps
/// the customer owner only and never references a table it does not create.
/// </summary>
public sealed class Address : AuditableEntity
{
    private Address()
    {
    }

    public Guid CustomerProfileId { get; private set; }

    public string Label { get; private set; } = null!;

    public string RecipientName { get; private set; } = null!;

    public string Phone { get; private set; } = null!;

    public string CountryCode { get; private set; } = "EG";

    public string Governorate { get; private set; } = null!;

    public string City { get; private set; } = null!;

    public string? District { get; private set; }

    public string StreetLine1 { get; private set; } = null!;

    public string? StreetLine2 { get; private set; }

    public string? BuildingNumber { get; private set; }

    public string? Floor { get; private set; }

    public string? Apartment { get; private set; }

    public string? PostalCode { get; private set; }

    public bool IsDefaultShipping { get; private set; }

    public bool IsDefaultBilling { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public static Address Create(
        Guid customerProfileId,
        string label,
        string recipientName,
        string phone,
        string governorate,
        string city,
        string streetLine1,
        DateTimeOffset now,
        string? district = null,
        string? streetLine2 = null,
        string? buildingNumber = null,
        string? floor = null,
        string? apartment = null,
        string? postalCode = null)
    {
        if (string.IsNullOrWhiteSpace(governorate) || string.IsNullOrWhiteSpace(city))
        {
            throw new BadRequestException(SouqSmart.Domain.Localization.ErrorCodes.ValidationError);
        }

        return new Address
        {
            CustomerProfileId = customerProfileId,
            Label = label.Trim(),
            RecipientName = recipientName.Trim(),
            Phone = phone.Trim(),
            Governorate = governorate.Trim(),
            City = city.Trim(),
            District = Trim(district),
            StreetLine1 = streetLine1.Trim(),
            StreetLine2 = Trim(streetLine2),
            BuildingNumber = Trim(buildingNumber),
            Floor = Trim(floor),
            Apartment = Trim(apartment),
            PostalCode = Trim(postalCode),
            CreatedAt = now,
        };
    }

    public void Update(
        string label,
        string recipientName,
        string phone,
        string governorate,
        string city,
        string streetLine1,
        DateTimeOffset now,
        string? district = null,
        string? streetLine2 = null,
        string? buildingNumber = null,
        string? floor = null,
        string? apartment = null,
        string? postalCode = null)
    {
        Label = label.Trim();
        RecipientName = recipientName.Trim();
        Phone = phone.Trim();
        Governorate = governorate.Trim();
        City = city.Trim();
        District = Trim(district);
        StreetLine1 = streetLine1.Trim();
        StreetLine2 = Trim(streetLine2);
        BuildingNumber = Trim(buildingNumber);
        Floor = Trim(floor);
        Apartment = Trim(apartment);
        PostalCode = Trim(postalCode);
        MarkUpdated(now);
    }

    public void MakeDefaultShipping(DateTimeOffset now, bool isDefault)
    {
        IsDefaultShipping = isDefault;
        MarkUpdated(now);
    }

    public void Archive(DateTimeOffset now)
    {
        ArchivedAt = now;
        MarkUpdated(now);
    }

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
