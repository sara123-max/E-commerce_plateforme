namespace CleanArchitecture.Domain.Enums;

/// <summary>
/// Life of a staff invitation (US-010, D52). "Expired" is decided by the date while the row is still Pending;
/// the row is only marked Expired when a new invitation replaces it.
/// </summary>
public enum InvitationStatus
{
    Pending = 1,
    Accepted = 2,
    Revoked = 3,
    Expired = 4
}
