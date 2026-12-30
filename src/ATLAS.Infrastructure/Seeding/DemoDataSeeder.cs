using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Infrastructure.Seeding;

/// <summary>
/// Creates clearly artificial demo data for presentations: well-known book titles, invented members, a few loans
/// (some overdue), one fine and one reservation. ISBNs are placeholders with an unassigned prefix, not real ISBNs.
/// Only runs on an empty catalog.
/// </summary>
public static class DemoDataSeeder
{
    private static readonly (string Title, string Author, string Category, int Year)[] Books =
    [
        ("Nutuk", "Mustafa Kemal Atatürk", "History", 1927),
        ("Tutunamayanlar", "Oğuz Atay", "Novel", 1971),
        ("Kürk Mantolu Madonna", "Sabahattin Ali", "Novel", 1943),
        ("İnce Memed", "Yaşar Kemal", "Novel", 1955),
        ("Saatleri Ayarlama Enstitüsü", "Ahmet Hamdi Tanpınar", "Novel", 1962),
        ("Huzur", "Ahmet Hamdi Tanpınar", "Novel", 1949),
        ("Çalıkuşu", "Reşat Nuri Güntekin", "Novel", 1922),
        ("Sinekli Bakkal", "Halide Edib Adıvar", "Novel", 1936),
        ("Suç ve Ceza", "Fyodor Dostoyevski", "Classics", 1866),
        ("Karamazov Kardeşler", "Fyodor Dostoyevski", "Classics", 1880),
        ("Savaş ve Barış", "Lev Tolstoy", "Classics", 1869),
        ("Don Kişot", "Miguel de Cervantes", "Classics", 1605),
        ("1984", "George Orwell", "Science Fiction", 1949),
        ("Hayvan Çiftliği", "George Orwell", "Classics", 1945),
        ("Fahrenheit 451", "Ray Bradbury", "Science Fiction", 1953),
        ("Dune", "Frank Herbert", "Science Fiction", 1965),
        ("Vakıf", "Isaac Asimov", "Science Fiction", 1951),
        ("Sapiens", "Yuval Noah Harari", "History", 2011),
        ("Clean Code", "Robert C. Martin", "Software Engineering", 2008),
        ("The Pragmatic Programmer", "Andrew Hunt, David Thomas", "Software Engineering", 1999),
        ("Design Patterns", "Erich Gamma, Richard Helm, Ralph Johnson, John Vlissides", "Software Engineering", 1994),
        ("Refactoring", "Martin Fowler", "Software Engineering", 1999),
        ("Domain-Driven Design", "Eric Evans", "Software Engineering", 2003),
        ("Introduction to Algorithms", "Thomas H. Cormen, Charles E. Leiserson", "Computer Science", 1990),
        ("Operating System Concepts", "Abraham Silberschatz", "Computer Science", 1983),
        ("Database System Concepts", "Abraham Silberschatz, Henry F. Korth", "Computer Science", 1986),
        ("Computer Networking: A Top-Down Approach", "James F. Kurose, Keith W. Ross", "Computer Science", 2000),
        ("Küçük Prens", "Antoine de Saint-Exupéry", "Classics", 1943),
        ("Simyacı", "Paulo Coelho", "Novel", 1988),
        ("Sefiller", "Victor Hugo", "Classics", 1862),
    ];

    private static readonly string[] FirstNames = ["Ahmet", "Mehmet", "Ayşe", "Fatma", "Mustafa", "Elif", "Zeynep", "Emre", "Can", "Deniz", "Selin", "Burak", "Merve", "Kaan", "Ece", "Ali"];
    private static readonly string[] LastNames = ["Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Aydın", "Öztürk", "Arslan", "Doğan"];

    public static async Task<bool> SeedAsync(AtlasDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        if (await db.Books.AnyAsync(ct)) return false;
        var admin = await db.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(ct)
                    ?? throw new InvalidOperationException("Create the initial administrator before loading demo data.");
        var rnd = new Random(42);

        var categories = Books.Select(b => b.Category).Distinct().ToDictionary(n => n, n => new Category { Name = n });
        var authors = Books.SelectMany(b => b.Author.Split(", ")).Distinct().ToDictionary(n => n, n => new Author().WithName(n));
        db.Categories.AddRange(categories.Values);
        db.Authors.AddRange(authors.Values);
        var publisher = new Publisher { Name = "Demo Publishing" };
        db.Publishers.Add(publisher);

        var bookEntities = new List<Book>();
        for (var i = 0; i < Books.Length; i++)
        {
            var (title, author, category, year) = Books[i];
            var book = new Book
            {
                Title = title, Isbn = PlaceholderIsbn(i), PublicationYear = year, Category = categories[category], Publisher = publisher,
                Description = "Demo record for presentation purposes."
            };
            foreach (var a in author.Split(", ")) book.BookAuthors.Add(new BookAuthor { Author = authors[a] });
            var copies = 1 + rnd.Next(3);
            for (var c = 1; c <= copies; c++)
                book.Copies.Add(new BookCopy { Barcode = $"D{i + 1:D3}-{c:D2}", ShelfLocation = $"{(char)('A' + i % 6)}-{1 + i % 9}", Status = CopyStatus.Available });
            bookEntities.Add(book);
        }
        db.Books.AddRange(bookEntities);

        var members = new List<Member>();
        for (var i = 0; i < 20; i++)
            members.Add(new Member
            {
                MemberNumber = $"M{i + 1:D5}", FullName = $"{FirstNames[i % FirstNames.Length]} {LastNames[(i * 3) % LastNames.Length]}",
                Email = $"demo.member{i + 1}@example.com", Phone = $"0500 000 {i + 1:D4}", Address = "Demo address", RegisteredAtUtc = nowUtc.AddDays(-rnd.Next(30, 400))
            });
        db.Members.AddRange(members);
        await db.SaveChangesAsync(ct);

        // History: past returned loans, a few active, and some overdue ones.
        var copyPool = bookEntities.SelectMany(b => b.Copies).ToList();
        for (var i = 0; i < 40; i++)
        {
            var copy = copyPool[rnd.Next(copyPool.Count)];
            var member = members[rnd.Next(members.Count)];
            var loaned = nowUtc.AddDays(-rnd.Next(20, 120));
            db.Loans.Add(new Loan { BookCopy = copy, Member = member, LoanedAtUtc = loaned, DueAtUtc = loaned.AddDays(14),
                ReturnedAtUtc = loaned.AddDays(5 + rnd.Next(12)), IssuedByUserId = admin.Id, ReturnedByUserId = admin.Id });
        }
        await db.SaveChangesAsync(ct);

        var activeCopies = copyPool.Where(c => c.Status == CopyStatus.Available).OrderBy(_ => rnd.Next()).Take(12).ToList();
        for (var i = 0; i < activeCopies.Count; i++)
        {
            var overdue = i < 3;
            var loaned = overdue ? nowUtc.AddDays(-(20 + i)) : nowUtc.AddDays(-rnd.Next(1, 12));
            var copy = activeCopies[i];
            copy.Status = CopyStatus.OnLoan;
            db.Loans.Add(new Loan { BookCopy = copy, Member = members[i], LoanedAtUtc = loaned, DueAtUtc = loaned.AddDays(14), IssuedByUserId = admin.Id });
        }
        await db.SaveChangesAsync(ct);

        var paid = await db.Loans.Include(l => l.Member).FirstAsync(l => l.ReturnedAtUtc != null, ct);
        db.Fines.Add(new Fine { Loan = paid, MemberId = paid.MemberId, Amount = 3.50m, Reason = "Late return (demo).", Status = FineStatus.Unpaid });
        await db.SaveChangesAsync(ct);
        return true;
    }

    public sealed record DemoAccount(string Username, string Role, string Password);

    /// <summary>
    /// Loads the demo catalog and creates two demo staff accounts (librarian, staff) with random one-time passwords
    /// that are returned to the caller to display once. Nothing is stored in plain text.
    /// </summary>
    public static async Task<List<DemoAccount>?> SeedWithAccountsAsync(AtlasDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        if (!await SeedAsync(db, nowUtc, ct)) return null;
        var hasher = new BCryptPasswordHasher();
        var accounts = new List<DemoAccount>();
        foreach (var (username, name, role) in new[] { ("librarian", "Demo Librarian", RoleNames.Librarian), ("staff", "Demo Staff", RoleNames.Staff) })
        {
            if (await db.Users.AnyAsync(u => u.Username == username, ct)) continue;
            var password = RandomPassword();
            var user = new User { Username = username, DisplayName = name, Email = $"{username}@example.com", PasswordHash = hasher.Hash(password) };
            user.UserRoles.Add(new UserRole { Role = await db.Roles.FirstAsync(r => r.Name == role, ct) });
            db.Users.Add(user);
            accounts.Add(new DemoAccount(username, role, password));
        }
        await db.SaveChangesAsync(ct);
        return accounts;
    }

    private static string RandomPassword()
    {
        const string letters = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKMNPQRSTUVWXYZ";
        const string digits = "23456789";
        var chars = new char[12];
        for (var i = 0; i < chars.Length; i++)
        {
            var pool = i % 3 == 2 ? digits : letters;
            chars[i] = pool[System.Security.Cryptography.RandomNumberGenerator.GetInt32(pool.Length)];
        }
        return new string(chars);
    }

    private static Author WithName(this Author a, string name) { a.FullName = name; return a; }

    /// <summary>Valid-format ISBN-13 with the unassigned 999 prefix so it can never collide with a real book.</summary>
    private static string PlaceholderIsbn(int index)
    {
        var body = $"999{index + 1:D9}";
        var sum = 0;
        for (var i = 0; i < 12; i++) sum += (body[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return body + ((10 - sum % 10) % 10);
    }
}
