using ATLAS.Domain.Common;
using ATLAS.Domain.Enums;

namespace ATLAS.Domain.Entities;

public class Role : Entity
{
    public string Name { get; set; } = "";
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class User : Entity
{
    public string Username { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutEndUtc { get; set; }
    public DateTime? LastLoginUtc { get; set; }
    public ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();
}

public class UserRole
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int RoleId { get; set; }
    public Role Role { get; set; } = null!;
}

public class Member : Entity
{
    public string MemberNumber { get; set; } = "";
    public string FullName { get; set; } = "";
    public string Email { get; set; } = "";
    public string Phone { get; set; } = "";
    public string Address { get; set; } = "";
    public MemberStatus Status { get; set; } = MemberStatus.Active;
    public DateTime RegisteredAtUtc { get; set; }
    public ICollection<Loan> Loans { get; set; } = new List<Loan>();
}

public class Author : Entity
{
    public string FullName { get; set; } = "";
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
}

public class Category : Entity
{
    public string Name { get; set; } = "";
}

public class Publisher : Entity
{
    public string Name { get; set; } = "";
}

public class Book : Entity
{
    public string Title { get; set; } = "";
    public string Isbn { get; set; } = "";
    public int? PublicationYear { get; set; }
    public string Description { get; set; } = "";
    public string? CoverImagePath { get; set; }
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public int? PublisherId { get; set; }
    public Publisher? Publisher { get; set; }
    /// <summary>Books are archived, never deleted, to preserve loan history.</summary>
    public bool IsArchived { get; set; }
    public ICollection<BookAuthor> BookAuthors { get; set; } = new List<BookAuthor>();
    public ICollection<BookCopy> Copies { get; set; } = new List<BookCopy>();
}

public class BookAuthor
{
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int AuthorId { get; set; }
    public Author Author { get; set; } = null!;
}

public class BookCopy : Entity
{
    public string Barcode { get; set; } = "";
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public CopyStatus Status { get; set; } = CopyStatus.Available;
    public string ShelfLocation { get; set; } = "";
}

public class Loan : Entity
{
    public int BookCopyId { get; set; }
    public BookCopy BookCopy { get; set; } = null!;
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public DateTime LoanedAtUtc { get; set; }
    public DateTime DueAtUtc { get; set; }
    public DateTime? ReturnedAtUtc { get; set; }
    public int IssuedByUserId { get; set; }
    public User IssuedByUser { get; set; } = null!;
    public int? ReturnedByUserId { get; set; }
    public User? ReturnedByUser { get; set; }
    public int RenewalCount { get; set; }
    public bool IsActive => ReturnedAtUtc is null;
}

public class Reservation : Entity
{
    public int BookId { get; set; }
    public Book Book { get; set; } = null!;
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    /// <summary>Copy being held for the member once the reservation is ReadyForPickup.</summary>
    public int? BookCopyId { get; set; }
    public BookCopy? BookCopy { get; set; }
    public DateTime ReservedAtUtc { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
    public ReservationStatus Status { get; set; } = ReservationStatus.Pending;
}

public class Fine : Entity
{
    public int LoanId { get; set; }
    public Loan Loan { get; set; } = null!;
    public int MemberId { get; set; }
    public Member Member { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Reason { get; set; } = "";
    public FineStatus Status { get; set; } = FineStatus.Unpaid;
    public int? WaivedByUserId { get; set; }
    public string? WaiverReason { get; set; }
    public ICollection<FinePayment> Payments { get; set; } = new List<FinePayment>();
}

public class FinePayment : Entity
{
    public int FineId { get; set; }
    public Fine Fine { get; set; } = null!;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public DateTime PaidAtUtc { get; set; }
    public int ReceivedByUserId { get; set; }
}

public class AuditLog
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string Username { get; set; } = "";
    public string Action { get; set; } = "";
    public string EntityType { get; set; } = "";
    public string? EntityId { get; set; }
    /// <summary>Human-readable details. Must never contain passwords or hashes.</summary>
    public string Details { get; set; } = "";
    public DateTime OccurredAtUtc { get; set; }
}

public class Notification : Entity
{
    public int? UserId { get; set; }
    public string Title { get; set; } = "";
    public string Message { get; set; } = "";
    public NotificationType Type { get; set; } = NotificationType.Info;
    public bool IsRead { get; set; }
}

public class ApplicationSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
    public DateTime? UpdatedAtUtc { get; set; }
}
