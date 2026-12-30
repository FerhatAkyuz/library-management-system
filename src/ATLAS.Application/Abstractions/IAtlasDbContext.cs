using ATLAS.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ATLAS.Application.Abstractions;

/// <summary>Persistence abstraction used by application services (implemented in Infrastructure).</summary>
public interface IAtlasDbContext
{
    DbSet<User> Users { get; }
    DbSet<Role> Roles { get; }
    DbSet<UserRole> UserRoles { get; }
    DbSet<Member> Members { get; }
    DbSet<Book> Books { get; }
    DbSet<BookCopy> BookCopies { get; }
    DbSet<Author> Authors { get; }
    DbSet<BookAuthor> BookAuthors { get; }
    DbSet<Category> Categories { get; }
    DbSet<Publisher> Publishers { get; }
    DbSet<Loan> Loans { get; }
    DbSet<Reservation> Reservations { get; }
    DbSet<Fine> Fines { get; }
    DbSet<FinePayment> FinePayments { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<ApplicationSetting> ApplicationSettings { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);
}
