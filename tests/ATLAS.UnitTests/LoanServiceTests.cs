using ATLAS.Application.Settings;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ATLAS.UnitTests;

public class LoanServiceTests
{
    [Fact]
    public async Task Checkout_Succeeds_AndMarksCopyOnLoan()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, copies) = await h.AddBookAsync();
        var r = await h.Loans.CheckoutAsync(copies[0].Barcode, m.Id);
        Assert.True(r.Success, r.Error);
        Assert.Equal(CopyStatus.OnLoan, (await h.Db.BookCopies.FirstAsync()).Status);
        Assert.Equal(h.Clock.UtcNow.AddDays(14), (await h.Db.Loans.FirstAsync()).DueAtUtc);
    }

    [Fact]
    public async Task Checkout_Fails_WhenCopyAlreadyOnLoan()
    {
        using var h = new TestHost();
        var m1 = await h.AddMemberAsync("A"); var m2 = await h.AddMemberAsync("B"); var (_, c) = await h.AddBookAsync();
        Assert.True((await h.Loans.CheckoutAsync(c[0].Barcode, m1.Id)).Success);
        var second = await h.Loans.CheckoutAsync(c[0].Barcode, m2.Id);
        Assert.False(second.Success);
    }

    [Fact]
    public async Task Checkout_Fails_ForSuspendedMember()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(status: MemberStatus.Suspended); var (_, c) = await h.AddBookAsync();
        Assert.False((await h.Loans.CheckoutAsync(c[0].Barcode, m.Id)).Success);
    }

    [Fact]
    public async Task Checkout_Fails_WhenLimitReached()
    {
        using var h = new TestHost();
        await h.Settings.SetAsync(SettingKeys.MaxActiveLoans, "1");
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync("Two", 2);
        Assert.True((await h.Loans.CheckoutAsync(c[0].Barcode, m.Id)).Success);
        Assert.False((await h.Loans.CheckoutAsync(c[1].Barcode, m.Id)).Success);
    }

    [Fact]
    public async Task Checkout_Fails_WhenMemberHasOverdueLoan()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync("Two", 2);
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(20));
        var r = await h.Loans.CheckoutAsync(c[1].Barcode, m.Id);
        Assert.False(r.Success);
        Assert.Contains("overdue", r.Error!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Return_OnTime_NoFine_CopyAvailableAgain()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(3));
        var r = await h.Loans.ReturnAsync(c[0].Barcode);
        Assert.True(r.Success, r.Error);
        Assert.Equal(0m, r.Value!.FineAmount);
        Assert.Equal(CopyStatus.Available, (await h.Db.BookCopies.FirstAsync()).Status);
        Assert.Empty(h.Db.Fines);
    }

    [Fact]
    public async Task Return_Late_CreatesDecimalFine()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(14 + 4));
        var r = await h.Loans.ReturnAsync(c[0].Barcode);
        Assert.Equal(2.00m, r.Value!.FineAmount); // 4 days * 0.50
        var fine = await h.Db.Fines.SingleAsync();
        Assert.Equal(FineStatus.Unpaid, fine.Status);
        Assert.Equal(2.00m, fine.Amount);
    }

    [Fact]
    public async Task Return_Twice_IsRejected()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, m.Id);
        Assert.True((await h.Loans.ReturnAsync(c[0].Barcode)).Success);
        Assert.False((await h.Loans.ReturnAsync(c[0].Barcode)).Success);
    }

    [Fact]
    public async Task Return_ActivatesFirstPendingReservation_AndHoldsCopy()
    {
        using var h = new TestHost();
        var a = await h.AddMemberAsync("A"); var b = await h.AddMemberAsync("B"); var (book, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, a.Id);
        Assert.True((await h.Reservations.CreateAsync(book.Id, b.Id)).Success);
        var ret = await h.Loans.ReturnAsync(c[0].Barcode);
        Assert.True(ret.Value!.ReservationActivated);
        Assert.Equal(CopyStatus.Reserved, (await h.Db.BookCopies.FirstAsync()).Status);

        var third = await h.AddMemberAsync("C");
        Assert.False((await h.Loans.CheckoutAsync(c[0].Barcode, third.Id)).Success);
        Assert.True((await h.Loans.CheckoutAsync(c[0].Barcode, b.Id)).Success);
        Assert.Equal(ReservationStatus.Fulfilled, (await h.Db.Reservations.SingleAsync()).Status);
    }

    [Fact]
    public async Task Renew_ExtendsDueDate_UntilLimit()
    {
        using var h = new TestHost();
        var m = await h.AddMemberAsync(); var (_, c) = await h.AddBookAsync();
        var id = (await h.Loans.CheckoutAsync(c[0].Barcode, m.Id)).Value;
        Assert.True((await h.Loans.RenewAsync(id)).Success);
        Assert.True((await h.Loans.RenewAsync(id)).Success);
        Assert.False((await h.Loans.RenewAsync(id)).Success);
    }

    [Fact]
    public async Task ExpiredReservation_PassesCopyToNextInQueue()
    {
        using var h = new TestHost();
        var a = await h.AddMemberAsync("A"); var b = await h.AddMemberAsync("B"); var c2 = await h.AddMemberAsync("C");
        var (book, c) = await h.AddBookAsync();
        await h.Loans.CheckoutAsync(c[0].Barcode, a.Id);
        await h.Reservations.CreateAsync(book.Id, b.Id);
        h.Clock.Advance(TimeSpan.FromMinutes(1));
        await h.Reservations.CreateAsync(book.Id, c2.Id);
        await h.Loans.ReturnAsync(c[0].Barcode);

        h.Clock.Advance(TimeSpan.FromDays(4));
        Assert.Equal(1, await h.Reservations.ExpireOverdueAsync());
        var list = await h.Db.Reservations.OrderBy(r => r.Id).ToListAsync();
        Assert.Equal(ReservationStatus.Expired, list[0].Status);
        Assert.Equal(ReservationStatus.ReadyForPickup, list[1].Status);
    }
}
