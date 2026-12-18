using SouqSmart.Domain.Enums;

namespace SouqSmart.Application.Common.Abstractions;

/// <summary>Installation scheduling and duplicate-request configuration (OD-36 stays open policy).</summary>
public interface IInstallationSettings
{
    int WorkingHoursStartUtc { get; }
    int WorkingHoursEndUtc { get; }
    int SlotCapacityPerWindow { get; }
    int DuplicateRescheduleWindowSeconds { get; }
}

public sealed record PreferredWindowInput(DateOnly Date, TimeOnly From, TimeOnly To)
{
    public DateTimeOffset StartUtc => new(Date, From, TimeSpan.Zero);
    public DateTimeOffset EndUtc => new(Date, To, TimeSpan.Zero);
}

/// <summary>Consultation feature/expiry configuration. No pricing value is ever invented.</summary>
public interface IConsultationSettings
{
    bool IsChannelEnabled(ConsultationChannel channel);

    /// <summary>True when the deployment is offering a paid consultation.</summary>
    bool PaidConsultationEnabled { get; }

    /// <summary>True only when a pricing policy has been approved. Paid + not approved => POLICY_TBD.</summary>
    bool PricingApproved { get; }

    TimeSpan DuplicateWindow { get; }

    TimeSpan ExpiryWindow { get; }
}
