using ATLAS.Application.Abstractions;
using ATLAS.Application.Common;
using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Catalog;

public sealed record BookListItem(int Id, string Title, string Authors, string Isbn, string Category, string Publisher,
    int? PublicationYear, int TotalCopies, int AvailableCopies, bool IsArchived);

public sealed record BookInput(int? Id, string Title, string Isbn, string AuthorsCsv, string? Category, string? Publisher,
    int? PublicationYear, string Description, string? CoverImagePath);

public sealed record CopyItem(int Id, string Barcode, string Status, string ShelfLocation);

public sealed class CatalogService(IAtlasDbContext db, AuditWriter audit)
{
    public async Task<List<BookListItem>> SearchAsync(string? text, bool includeArchived = false, CancellationToken ct = default)
    {
        var q = db.Books.AsNoTracking().AsQueryable();
        if (!includeArchived) q = q.Where(b => !b.IsArchived);
        if (!string.IsNullOrWhiteSpace(text))
        {
            var t = text.Trim();
            q = q.Where(b => b.Title.Contains(t) || b.Isbn.Contains(t)
                || b.BookAuthors.Any(a => a.Author.FullName.Contains(t))
                || (b.Category != null && b.Category.Name.Contains(t)));
        }
        var rows = await q.OrderBy(b => b.Title).Take(2000).Select(b => new
        {
            b.Id, b.Title, Authors = b.BookAuthors.Select(a => a.Author.FullName).ToList(),
            b.Isbn, Category = b.Category != null ? b.Category.Name : "", Publisher = b.Publisher != null ? b.Publisher.Name : "",
            b.PublicationYear,
            Total = b.Copies.Count(c => c.Status != CopyStatus.Archived),
            Available = b.Copies.Count(c => c.Status == CopyStatus.Available),
            b.IsArchived
        }).ToListAsync(ct);
        return rows.Select(r => new BookListItem(r.Id, r.Title, string.Join(", ", r.Authors), r.Isbn, r.Category, r.Publisher,
            r.PublicationYear, r.Total, r.Available, r.IsArchived)).ToList();
    }

    public static string NormalizeIsbn(string? isbn) =>
        new string((isbn ?? "").Where(c => char.IsLetterOrDigit(c)).ToArray()).ToUpperInvariant();

    public async Task<Result<int>> SaveBookAsync(BookInput input, CancellationToken ct = default)
    {
        var title = (input.Title ?? "").Trim();
        if (title.Length == 0) return Result<int>.Fail("Title is required.");
        var isbn = NormalizeIsbn(input.Isbn);
        if (isbn.Length > 0 && isbn.Length is not (10 or 13)) return Result<int>.Fail("ISBN must have 10 or 13 characters.");
        if (input.PublicationYear is { } y && (y < 1000 || y > DateTime.UtcNow.Year + 1)) return Result<int>.Fail("Publication year is not valid.");

        if (isbn.Length > 0 && await db.Books.AnyAsync(b => b.Isbn == isbn && b.Id != (input.Id ?? 0), ct))
            return Result<int>.Fail("A book with this ISBN already exists (duplicate).");

        Book book;
        if (input.Id is { } id)
        {
            book = await db.Books.Include(b => b.BookAuthors).FirstOrDefaultAsync(b => b.Id == id, ct) ?? throw new InvalidOperationException("Book not found.");
            book.BookAuthors.Clear();
        }
        else { book = new Book(); db.Books.Add(book); }

        book.Title = title; book.Isbn = isbn; book.PublicationYear = input.PublicationYear;
        book.Description = (input.Description ?? "").Trim(); book.CoverImagePath = input.CoverImagePath;
        book.Category = await GetOrCreateCategoryAsync(input.Category, ct);
        book.Publisher = await GetOrCreatePublisherAsync(input.Publisher, ct);
        foreach (var name in (input.AuthorsCsv ?? "").Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var author = await db.Authors.FirstOrDefaultAsync(a => a.FullName == name, ct)
                         ?? db.Authors.Local.FirstOrDefault(a => a.FullName == name)
                         ?? db.Authors.Add(new Author { FullName = name }).Entity;
            book.BookAuthors.Add(new BookAuthor { Author = author });
        }
        await db.SaveChangesAsync(ct);
        audit.Add(input.Id is null ? "BookCreated" : "BookUpdated", "Book", book.Id, $"'{title}'");
        await db.SaveChangesAsync(ct);
        return Result<int>.Ok(book.Id);
    }

    private async Task<Category?> GetOrCreateCategoryAsync(string? name, CancellationToken ct)
    {
        name = name?.Trim(); if (string.IsNullOrEmpty(name)) return null;
        return await db.Categories.FirstOrDefaultAsync(c => c.Name == name, ct)
               ?? db.Categories.Local.FirstOrDefault(c => c.Name == name)
               ?? db.Categories.Add(new Category { Name = name }).Entity;
    }

    private async Task<Publisher?> GetOrCreatePublisherAsync(string? name, CancellationToken ct)
    {
        name = name?.Trim(); if (string.IsNullOrEmpty(name)) return null;
        return await db.Publishers.FirstOrDefaultAsync(c => c.Name == name, ct)
               ?? db.Publishers.Local.FirstOrDefault(c => c.Name == name)
               ?? db.Publishers.Add(new Publisher { Name = name }).Entity;
    }

    /// <summary>Archives a book (never deletes). Refused while any copy is on loan.</summary>
    public async Task<Result> ArchiveBookAsync(int bookId, CancellationToken ct = default)
    {
        var book = await db.Books.Include(b => b.Copies).FirstOrDefaultAsync(b => b.Id == bookId, ct);
        if (book is null) return Result.Fail("Book not found.");
        if (book.Copies.Any(c => c.Status is CopyStatus.OnLoan or CopyStatus.Reserved)) return Result.Fail("Cannot archive: a copy is on loan or reserved.");
        book.IsArchived = true;
        foreach (var c in book.Copies) c.Status = CopyStatus.Archived;
        audit.Add("BookArchived", "Book", book.Id, $"'{book.Title}' archived.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> RestoreBookAsync(int bookId, CancellationToken ct = default)
    {
        var book = await db.Books.Include(b => b.Copies).FirstOrDefaultAsync(b => b.Id == bookId, ct);
        if (book is null) return Result.Fail("Book not found.");
        book.IsArchived = false;
        foreach (var c in book.Copies.Where(c => c.Status == CopyStatus.Archived)) c.Status = CopyStatus.Available;
        audit.Add("BookRestored", "Book", book.Id, $"'{book.Title}' restored.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<List<CopyItem>> GetCopiesAsync(int bookId, CancellationToken ct = default) =>
        await db.BookCopies.AsNoTracking().Where(c => c.BookId == bookId).OrderBy(c => c.Barcode)
            .Select(c => new CopyItem(c.Id, c.Barcode, c.Status.ToString(), c.ShelfLocation)).ToListAsync(ct);

    public async Task<Result> AddCopiesAsync(int bookId, int count, string shelfLocation, CancellationToken ct = default)
    {
        if (count is < 1 or > 100) return Result.Fail("Copy count must be between 1 and 100.");
        var book = await db.Books.FirstOrDefaultAsync(b => b.Id == bookId, ct);
        if (book is null || book.IsArchived) return Result.Fail("Book not found or archived.");
        var existing = await db.BookCopies.CountAsync(c => c.BookId == bookId, ct);
        for (var i = 1; i <= count; i++)
            db.BookCopies.Add(new BookCopy { BookId = bookId, Barcode = $"B{bookId:D6}-{existing + i:D3}", ShelfLocation = (shelfLocation ?? "").Trim(), Status = CopyStatus.Available });
        audit.Add("CopiesAdded", "Book", bookId, $"{count} copy(ies) added.");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> SetCopyStatusAsync(int copyId, CopyStatus status, CancellationToken ct = default)
    {
        if (status is not (CopyStatus.Available or CopyStatus.Lost or CopyStatus.Damaged)) return Result.Fail("Status not allowed here.");
        var copy = await db.BookCopies.FirstOrDefaultAsync(c => c.Id == copyId, ct);
        if (copy is null) return Result.Fail("Copy not found.");
        if (copy.Status is CopyStatus.OnLoan or CopyStatus.Reserved) return Result.Fail("Copy is on loan or reserved.");
        copy.Status = status;
        audit.Add("CopyStatusChanged", "BookCopy", copy.Id, $"{copy.Barcode} -> {status}");
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }
}
