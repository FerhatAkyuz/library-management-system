namespace ATLAS.Domain.Enums;

public enum MemberStatus { Active = 1, Suspended = 2, Closed = 3 }
public enum CopyStatus { Available = 1, OnLoan = 2, Reserved = 3, Lost = 4, Damaged = 5, Archived = 6 }
public enum ReservationStatus { Pending = 1, ReadyForPickup = 2, Fulfilled = 3, Cancelled = 4, Expired = 5 }
public enum FineStatus { Unpaid = 1, PartiallyPaid = 2, Paid = 3, Waived = 4 }
public enum PaymentMethod { Cash = 1, Card = 2, Other = 3 }
public enum NotificationType { Info = 1, Warning = 2, Overdue = 3, ReservationReady = 4 }

public static class RoleNames
{
    public const string Administrator = "Administrator";
    public const string Librarian = "Librarian";
    public const string Staff = "Staff";
    public static readonly string[] All = [Administrator, Librarian, Staff];
}
