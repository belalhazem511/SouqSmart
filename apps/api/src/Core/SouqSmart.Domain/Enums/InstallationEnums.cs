namespace SouqSmart.Domain.Enums;

/// <summary>Installation lifecycle (status machine §9).</summary>
public enum InstallationRequestStatus
{
    Requested,
    Assigned,
    Scheduled,
    InProgress,
    Completed,
    Cancelled,
    Failed,
}

/// <summary>
/// Appointment lifecycle. The accepted contract (fulfilment.md) extends the Phase 1 list with
/// `Requested`, `Failed` and `Rescheduled` so a reschedule can create a new row without mutating
/// the old one (amendment recorded in docs/backend/01-amendments.md).
/// </summary>
public enum InstallationAppointmentStatus
{
    Requested,
    Scheduled,
    InProgress,
    Completed,
    Failed,
    Cancelled,
    Rescheduled,
}

public enum ServiceProviderType
{
    Platform,
    Company,
    Independent,
}

public enum ServiceProviderStatus
{
    Pending,
    Approved,
    Suspended,
    Archived,
}

/// <summary>Consultation lifecycle (status machine §10).</summary>
public enum ConsultationRequestStatus
{
    Requested,
    Scheduled,
    Completed,
    Cancelled,
    Expired,
    NoShow,
}

/// <summary>Contract topic values (contracts/fulfilment.md). Differs from the Phase 1 proposal; recorded as an amendment.</summary>
public enum ConsultationTopic
{
    Design,
    ProductSelection,
    Installation,
    Other,
}

/// <summary>Preferred consultation channel; each value is feature-gated by configuration.</summary>
public enum ConsultationChannel
{
    Phone,
    Video,
    InPerson,
}
