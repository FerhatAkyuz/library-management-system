using ATLAS.Application.Catalog;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ATLAS.UnitTests;

public class CatalogAndFineTests
{
    [Fact]
    public async Task SaveBook_RejectsDuplicateIsbn()
    {
        using var h = new TestHost();
        var first = await h.Catalog.SaveBookAsync(new BookInput(null, "A", "978-3-16-148410-0", "X", null, null, 2000, "", null));
        Assert.True(first.Success, first.Error);
        var dup = await h.Catalog.SaveBookAsync(new BookInput(null, "B", "9783161484100", "Y", null, null, 2001, "", null));
        Assert.False(dup.Success);
    }

    [Fact]
    public async Task ArchiveBook_KeepsRow_AndBlocksWhileOnLoan()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (book, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        Assert.False((await h.Catalog.ArchiveBookAsync(book.Id)).Success);
        await h.Loans.ReturnAsync(c[0].Barcode);
        Assert.True((await h.Catalog.ArchiveBookAsync(book.Id)).Success);
        Assert.True(await h.Db.Books.AnyAsync(b => b.Id == book.Id && b.IsArchived));
    }

    [Fact]
    public async Task Search_FindsByAuthorAndReportsAvailability()
    {
        using var h = new TestHost();
        var r = await h.Catalog.SaveBookAsync(new BookInput(null, "Dune", "", "Frank Herbert", "Science Fiction", null, 1965, "", null));
        await h.Catalog.AddCopiesAsync(r.Value, 2, "A-1");
        var rows = await h.Catalog.SearchAsync("Herbert");
        var row = Assert.Single(rows);
        Assert.Equal(2, row.TotalCopies);
        Assert.Equal(2, row.AvailableCopies);
    }

    private static async Task<int> LateFineAsync(TestHost h)
    {
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(24));
        await h.Loans.ReturnAsync(c[0].Barcode);
        return (await h.Db.Fines.SingleAsync()).Id;
    }

    [Fact]
    public async Task Pay_Partial_ThenFull_SettlesFine()
    {
        using var h = new TestHost();
        var id = await LateFineAsync(h); // 10 days * 0.50 = 5.00
        Assert.True((await h.Fines.PayAsync(id, 2m, PaymentMethod.Cash)).Success);
        Assert.Equal(FineStatus.PartiallyPaid, (await h.Db.Fines.SingleAsync()).Status);
        Assert.False((await h.Fines.PayAsync(id, 4m, PaymentMethod.Cash)).Success);
        Assert.True((await h.Fines.PayAsync(id, 3m, PaymentMethod.Card)).Success);
        Assert.Equal(FineStatus.Paid, (await h.Db.Fines.SingleAsync()).Status);
    }

    [Fact]
    public async Task Waive_RequiresRoleAndReason()
    {
        using var h = new TestHost();
        var id = await LateFineAsync(h);
        Assert.False((await h.Fines.WaiveAsync(id, "")).Success);
        h.Session.SignIn(h.Librarian.Id, "staff", "Staff", [RoleNames.Staff]);
        Assert.False((await h.Fines.WaiveAsync(id, "kind gesture")).Success);
        h.Session.SignIn(h.Librarian.Id, "lib", "Lib", [RoleNames.Librarian]);
        Assert.True((await h.Fines.WaiveAsync(id, "kind gesture")).Success);
    }
}
