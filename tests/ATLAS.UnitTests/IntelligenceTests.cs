using ATLAS.Application.Catalog;
using ATLAS.Application.Intelligence;
using ATLAS.Domain.Enums;
using Xunit;

namespace ATLAS.UnitTests;

public class IntelligenceTests
{
    private static async Task<int> BookAsync(TestHost h, string title, string authors, string category, string themes, int copies = 1)
    {
        var r = await h.Catalog.SaveBookAsync(new BookInput(null, title, "", authors, category, null, 2000, $"Themes: {themes}.", null));
        await h.Catalog.AddCopiesAsync(r.Value, copies, "A-1");
        return r.Value;
    }

    [Fact]
    public async Task Recommender_PrefersSameCategoryAndThemes()
    {
        using var h = new TestHost();
        var dune = await BookAsync(h, "Dune", "Frank Herbert", "Science Fiction", "desert politics empire");
        var foundation = await BookAsync(h, "Foundation", "Isaac Asimov", "Science Fiction", "empire future politics");
        await BookAsync(h, "Pasta Basics", "Chef Anna", "Cooking", "kitchen recipes dough");
        var recs = await h.Recommender.SimilarToBookAsync(dune, 5);
        Assert.Equal(foundation, recs[0].BookId);
        Assert.Contains("Science Fiction", recs[0].Reason);
        Assert.DoesNotContain(recs, r => r.BookId == dune);
    }

    [Fact]
    public async Task Recommender_UsesCoBorrowing()
    {
        using var h = new TestHost();
        var a = await BookAsync(h, "Alpha", "Writer One", "Cat1", "aaa");
        var b = await BookAsync(h, "Bravo", "Writer Two", "Cat2", "bbb");
        await BookAsync(h, "Charlie", "Writer Three", "Cat3", "ccc");
        foreach (var name in new[] { "M1", "M2", "M3" })
        {
            var m = await h.AddMemberAsync(name);
            foreach (var id in new[] { a, b })
            {
                var copy = h.Db.BookCopies.First(c => c.BookId == id);
                Assert.True((await h.Loans.CheckoutAsync(copy.Barcode, m.Id)).Success);
                Assert.True((await h.Loans.ReturnAsync(copy.Barcode)).Success);
            }
        }
        var recs = await h.Recommender.SimilarToBookAsync(a, 3);
        Assert.Equal(b, recs[0].BookId);
        Assert.Contains("borrowed together by 3", recs[0].Reason);
    }

    [Fact]
    public async Task Recommender_ForMember_ExcludesAlreadyBorrowed()
    {
        using var h = new TestHost();
        var a = await BookAsync(h, "Alpha", "W One", "Science Fiction", "space");
        var b = await BookAsync(h, "Bravo", "W Two", "Science Fiction", "space");
        var m = await h.AddMemberAsync();
        var copy = h.Db.BookCopies.First(c => c.BookId == a);
        await h.Loans.CheckoutAsync(copy.Barcode, m.Id); await h.Loans.ReturnAsync(copy.Barcode);
        var recs = await h.Recommender.ForMemberAsync(m.Id, 5);
        Assert.Single(recs);
        Assert.Equal(b, recs[0].BookId);
    }

    [Theory]
    [InlineData(0, 0, 0, "Low")]
    [InlineData(10, 0, 0, "Low")]
    [InlineData(10, 8, 0, "High")]
    [InlineData(10, 3, 0, "Medium")]
    [InlineData(2, 0, 2, "High")]
    public void RiskScore_Levels(int loans, int late, int overdueNow, string level) =>
        Assert.Equal(level, RiskService.Score(1, "M1", "X", loans, late, overdueNow).Level);

    [Fact]
    public async Task Assistant_AnswersOverdue_InEnglishAndTurkish()
    {
        using var h = new TestHost();
        await BookAsync(h, "Dune", "Frank Herbert", "Science Fiction", "space", 2);
        var m = await h.AddMemberAsync("Ayşe Demir");
        var copy = h.Db.BookCopies.First();
        await h.Loans.CheckoutAsync(copy.Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(20));

        var en = await h.Assistant.AskAsync("Which books are overdue?");
        Assert.Contains("1 loan(s) are overdue", en.Text);
        Assert.Contains("Dune", en.Text);
        var tr = await h.Assistant.AskAsync("Geciken kitaplar hangileri?");
        Assert.Contains("1 ödünç gecikmiş", tr.Text);
    }

    [Fact]
    public async Task Assistant_Availability_WhoHas_AndRecommend()
    {
        using var h = new TestHost();
        var dune = await BookAsync(h, "Dune", "Frank Herbert", "Science Fiction", "desert", 2);
        await BookAsync(h, "Foundation", "Isaac Asimov", "Science Fiction", "empire");
        var m = await h.AddMemberAsync("Can Kaya");
        await h.Loans.CheckoutAsync(h.Db.BookCopies.First(c => c.BookId == dune).Barcode, m.Id);

        Assert.Contains("1 of 2 copies available", (await h.Assistant.AskAsync("Is Dune available?")).Text);
        Assert.Contains("Can Kaya", (await h.Assistant.AskAsync("Who has Dune?")).Text);
        Assert.Contains("Foundation", (await h.Assistant.AskAsync("Recommend books like Dune")).Text);
        Assert.Contains("Foundation", (await h.Assistant.AskAsync("dune kitabına benzer bir kitap öner")).Text);
    }

    [Fact]
    public async Task Assistant_Fines_Summary_AndFallback()
    {
        using var h = new TestHost();
        await BookAsync(h, "Dune", "Frank Herbert", "Science Fiction", "desert");
        var m = await h.AddMemberAsync();
        var copy = h.Db.BookCopies.First();
        await h.Loans.CheckoutAsync(copy.Barcode, m.Id);
        h.Clock.Advance(TimeSpan.FromDays(24));
        await h.Loans.ReturnAsync(copy.Barcode);

        Assert.Contains("Outstanding fines: 5.00", (await h.Assistant.AskAsync("How much do members owe in fines?")).Text);
        Assert.Contains("titles", (await h.Assistant.AskAsync("Give me a library summary")).Text);
        var unknown = await h.Assistant.AskAsync("qwerty zxcvb");
        Assert.Contains("did not understand", unknown.Text);
        Assert.NotEmpty(unknown.Suggestions);
    }

    [Fact]
    public void TextAnalysis_FoldsTurkishLetters() =>
        Assert.Equal("istanbul cocuk gunes", TextAnalysis.Normalize("İstanbul ÇOCUK Güneş"));
}
