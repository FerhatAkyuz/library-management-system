using ATLAS.Application.Abstractions;
using ATLAS.Application.Dashboard;
using ATLAS.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Intelligence;

public sealed record AssistantReply(string Text, IReadOnlyList<string> Suggestions);

/// <summary>
/// Library assistant that answers in Turkish or English. It is deliberately NOT a free-form language model:
/// it recognises intents with keyword rules, then answers from live database queries, so every figure it states is real.
/// Unknown questions get a helpful fallback instead of an invented answer.
/// </summary>
public sealed class AssistantService(IAtlasDbContext db, IClock clock, RecommendationService recommender, RiskService risk, DashboardService dashboard)
{
    private static readonly string[] TurkishMarkers = ["ı", "ş", "ğ", "ç", "ö", "ü", "gecik", "kac", "oner", "kimde", "ceza", "uye", "kitap", "musait", "mevcut", "ozet", "en cok", "merhaba", "nedir", "listele", "benzer", "populer", "borc", "durum"];

    public static IReadOnlyList<string> StarterQuestions(bool turkish) => turkish
        ? ["Geciken kitaplar hangileri?", "En çok okunan kitaplar neler?", "Kütüphane özeti", "Riskli üyeler kimler?", "Toplam ceza borcu ne kadar?"]
        : ["Which books are overdue?", "What are the most borrowed books?", "Give me a library summary", "Which members are at risk?", "How much do members owe in fines?"];

    public async Task<AssistantReply> AskAsync(string question, CancellationToken ct = default)
    {
        question = (question ?? "").Trim();
        var raw = question.ToLowerInvariant();
        var q = TextAnalysis.Normalize(question);
        var tr = TurkishMarkers.Any(m => raw.Contains(m) || q.Contains(m));
        string T(string en, string trText) => tr ? trText : en;
        var more = StarterQuestions(tr).ToList();

        if (q.Length == 0) return new(T("Ask me about loans, overdue books, fines, availability or recommendations.", "Ödünç, gecikme, ceza, stok durumu ya da kitap önerisi hakkında sorabilirsin."), more);
        if (Has(q, "merhaba", "selam", "hello", "hi ", "hey") && q.Length < 20 || Has(q, "yardim", "help", "neler yapabilirsin", "what can you do"))
            return new(T("I can: list overdue books, show who has a book, check availability, recommend similar books, show the most borrowed titles, summarise fines, rate late-return risk, and give library statistics. Mention a book title or member name in your question.",
                         "Şunları yapabilirim: geciken kitapları listelemek, bir kitabın kimde olduğunu söylemek, stok durumunu kontrol etmek, benzer kitap önermek, en çok okunanları göstermek, ceza özeti vermek, gecikme riskini değerlendirmek ve istatistik vermek. Sorunda bir kitap adı ya da üye adı geçirmen yeterli."), more);

        var book = await FindBookAsync(q, ct);
        var member = book is null ? await FindMemberAsync(q, ct) : null;

        // 1. recommendations
        if (Has(q, "oner", "benzer", "recommend", "similar", "like ", "okuyayim", "what should i read", "ne okuyayim"))
        {
            if (book is not null)
            {
                var recs = await recommender.SimilarToBookAsync(book.Id, 5, ct);
                return new(T($"If you liked '{book.Title}', try:\n", $"'{book.Title}' kitabını beğendiysen şunlara bak:\n") + Format(recs, tr), [T($"Who has '{book.Title}'?", $"'{book.Title}' kimde?")]);
            }
            if (member is not null)
            {
                var recs = await recommender.ForMemberAsync(member.Id, 5, ct);
                return new(T($"Recommendations for {member.FullName}, based on their borrowing history:\n", $"{member.FullName} için ödünç geçmişine göre öneriler:\n") + Format(recs, tr), more);
            }
            var pop = await recommender.PopularAsync(5, ct);
            return new(T("Tell me a book you enjoyed and I will find similar ones. Meanwhile, these are popular:\n", "Beğendiğin bir kitabı yaz, benzerlerini bulayım. Şimdilik popüler olanlar:\n") + Format(pop, tr), more);
        }

        // 2. who has a book
        if (book is not null && Has(q, "kimde", "who has", "who borrowed", "kim aldi", "kim odunc"))
        {
            var holders = await db.Loans.AsNoTracking().Where(l => l.ReturnedAtUtc == null && l.BookCopy.BookId == book.Id)
                .Select(l => new { l.Member.FullName, l.Member.MemberNumber, l.DueAtUtc }).ToListAsync(ct);
            if (holders.Count == 0) return new(T($"No one has '{book.Title}' right now.", $"'{book.Title}' şu an kimsede değil."), more);
            return new(T($"'{book.Title}' is on loan to:\n", $"'{book.Title}' şu kişilerde:\n") + string.Join("\n", holders.Select(h => $"- {h.FullName} ({h.MemberNumber}), " + T("due ", "iade tarihi ") + h.DueAtUtc.ToString("yyyy-MM-dd"))), more);
        }

        // 3. availability
        if (book is not null && Has(q, "musait", "mevcut", "stok", "available", "in stock", "var mi", "ödünç verilebilir"))
        {
            var info = await AvailabilityAsync(book.Id, ct);
            return new(T($"'{book.Title}': {info.Available} of {info.Total} copies available.", $"'{book.Title}': {info.Total} nüshadan {info.Available} tanesi müsait.")
                + (info.Available == 0 ? T(" You can reserve it.", " Rezervasyon yapılabilir.") : ""), more);
        }

        // 4. overdue
        if (Has(q, "gecik", "overdue", "late "))
        {
            var items = await dashboard.GetOverdueAsync(10, ct);
            var count = await db.Loans.CountAsync(l => l.ReturnedAtUtc == null && l.DueAtUtc < clock.UtcNow, ct);
            if (count == 0) return new(T("There are no overdue loans.", "Geciken ödünç yok."), more);
            return new(T($"{count} loan(s) are overdue. The longest overdue:\n", $"{count} ödünç gecikmiş durumda. En uzun gecikenler:\n")
                + string.Join("\n", items.Select(i => $"- '{i.Title}' - {i.MemberName}, " + T($"{-i.DaysLeft} day(s) late", $"{-i.DaysLeft} gün gecikmiş"))), [T("Which members are at risk?", "Riskli üyeler kimler?")]);
        }

        // 5. fines
        if (Has(q, "ceza", "borc", "fine", "owe"))
        {
            var open = await db.Fines.AsNoTracking().Where(f => f.Status == FineStatus.Unpaid || f.Status == FineStatus.PartiallyPaid)
                .Select(f => new { f.MemberId, f.Member.FullName, f.Amount, Paid = f.Payments.Sum(p => (decimal?)p.Amount) ?? 0m }).ToListAsync(ct);
            var perMember = open.GroupBy(f => new { f.MemberId, f.FullName }).Select(g => new { g.Key.FullName, Owed = g.Sum(x => x.Amount - x.Paid) }).OrderByDescending(x => x.Owed).ToList();
            if (member is not null)
            {
                var owed = perMember.FirstOrDefault(x => x.FullName == member.FullName)?.Owed ?? 0m;
                return new(T($"{member.FullName} owes {owed:N2}.", $"{member.FullName} kişisinin borcu {owed:N2}."), more);
            }
            return new(T($"Outstanding fines: {perMember.Sum(x => x.Owed):N2} across {perMember.Count} member(s). Highest:\n", $"Ödenmemiş toplam ceza: {perMember.Sum(x => x.Owed):N2}, {perMember.Count} üye. En yüksekler:\n")
                + string.Join("\n", perMember.Take(5).Select(x => $"- {x.FullName}: {x.Owed:N2}")), more);
        }

        // 6. risk
        if (Has(q, "risk", "guvenilir", "reliable"))
        {
            if (member is not null && await risk.ForMemberAsync(member.Id, ct) is { } r)
                return new(T($"{r.Member}: late-return risk {r.Level} ({r.Score}). {r.Explanation}", $"{r.Member}: gecikme riski {r.Level} ({r.Score}). {r.Explanation}"), more);
            var top = (await risk.ListAsync(200, ct)).Take(5).ToList();
            return new(T("Members with the highest late-return risk (heuristic from loan history):\n", "Gecikme riski en yüksek üyeler (ödünç geçmişinden hesaplanan sezgisel puan):\n")
                + string.Join("\n", top.Select(x => $"- {x.Member}: {x.Level} ({x.Score}) - {x.Explanation}")), more);
        }

        // 7. popular
        if (Has(q, "en cok", "populer", "most borrowed", "most popular", "top "))
        {
            var top = await dashboard.GetTopBooksAsync(5, ct);
            return new(T("Most borrowed titles:\n", "En çok ödünç alınan kitaplar:\n") + string.Join("\n", top.Select((t, i) => $"{i + 1}. {t.Label} ({t.Count})")), more);
        }

        // 8. member profile
        if (member is not null)
        {
            var r = await risk.ForMemberAsync(member.Id, ct);
            var active = await db.Loans.CountAsync(l => l.MemberId == member.Id && l.ReturnedAtUtc == null, ct);
            return new(T($"{member.FullName} ({member.MemberNumber}, {member.Status}): {active} active loan(s). ", $"{member.FullName} ({member.MemberNumber}, {member.Status}): {active} aktif ödünç. ")
                + (r is null ? "" : T($"Late-return risk: {r.Level}. {r.Explanation}", $"Gecikme riski: {r.Level}. {r.Explanation}")), [T($"Recommend books for {member.FullName}", $"{member.FullName} için kitap öner")]);
        }

        // 9. counts / summary
        if (Has(q, "kac", "how many", "count", "number of", "ozet", "summary", "durum", "status", "istatistik", "statistic"))
        {
            var k = await dashboard.GetKpisAsync(ct);
            return new(T($"Library summary: {k.Titles} titles ({k.Copies} copies, {k.AvailableCopies} available), {k.ActiveMembers} active members, {k.ActiveLoans} active loans of which {k.OverdueLoans} overdue, {k.OpenReservations} open reservations, outstanding fines {k.OutstandingFines:N2}.",
                         $"Kütüphane özeti: {k.Titles} başlık ({k.Copies} nüsha, {k.AvailableCopies} müsait), {k.ActiveMembers} aktif üye, {k.ActiveLoans} aktif ödünç (bunların {k.OverdueLoans} tanesi gecikmiş), {k.OpenReservations} açık rezervasyon, ödenmemiş ceza {k.OutstandingFines:N2}."), more);
        }

        // 10. book mentioned alone
        if (book is not null)
        {
            var info = await AvailabilityAsync(book.Id, ct);
            var recs = await recommender.SimilarToBookAsync(book.Id, 3, ct);
            return new(T($"'{book.Title}': {info.Available} of {info.Total} copies available. Similar books:\n", $"'{book.Title}': {info.Total} nüshadan {info.Available} müsait. Benzer kitaplar:\n") + Format(recs, tr),
                [T($"Who has '{book.Title}'?", $"'{book.Title}' kimde?")]);
        }

        return new(T("I did not understand that. I can answer questions about overdue loans, fines, availability, recommendations, risk and statistics. Try one of these:", "Bunu anlayamadım. Gecikmeler, cezalar, stok durumu, öneriler, risk ve istatistikler hakkında soru sorabilirsin. Şunlardan birini dene:"), more);
    }

    private static bool Has(string normalized, params string[] keys) => keys.Any(k => normalized.Contains(TextAnalysis.Normalize(k)));

    private static string Format(List<Recommendation> recs, bool tr) =>
        recs.Count == 0 ? (tr ? "(öneri bulunamadı)" : "(no recommendations found)")
            : string.Join("\n", recs.Select((r, i) => $"{i + 1}. {r.Title} - {r.Authors} [{r.Category}] ({(tr ? "uygunluk" : "match")} {r.Score}%; {(tr ? "müsait" : "available")}: {r.AvailableCopies}) - {r.Reason}"));

    private async Task<(int Total, int Available)> AvailabilityAsync(int bookId, CancellationToken ct)
    {
        var copies = await db.BookCopies.AsNoTracking().Where(c => c.BookId == bookId && c.Status != CopyStatus.Archived).Select(c => c.Status).ToListAsync(ct);
        return (copies.Count, copies.Count(s => s == CopyStatus.Available));
    }

    private sealed record BookRef(int Id, string Title);
    private sealed record MemberRef(int Id, string FullName, string MemberNumber, MemberStatus Status);

    private async Task<BookRef?> FindBookAsync(string normalizedQuestion, CancellationToken ct)
    {
        var books = await db.Books.AsNoTracking().Where(b => !b.IsArchived).Select(b => new { b.Id, b.Title }).ToListAsync(ct);
        BookRef? best = null; var bestScore = 0.0;
        foreach (var b in books)
        {
            var title = TextAnalysis.Normalize(b.Title);
            double score = 0;
            if (title.Length >= 3 && normalizedQuestion.Contains(title)) score = 10 + title.Length;
            else
            {
                var tokens = TextAnalysis.Tokens(b.Title, 4);
                if (tokens.Count >= 2)
                {
                    var hit = tokens.Count(t => normalizedQuestion.Contains(t));
                    if (hit >= 2 && hit >= Math.Ceiling(tokens.Count * 0.6)) score = hit;
                }
            }
            if (score > bestScore) { bestScore = score; best = new BookRef(b.Id, b.Title); }
        }
        return best;
    }

    private async Task<MemberRef?> FindMemberAsync(string normalizedQuestion, CancellationToken ct)
    {
        var members = await db.Members.AsNoTracking().Select(m => new { m.Id, m.FullName, m.MemberNumber, m.Status }).ToListAsync(ct);
        foreach (var m in members.OrderByDescending(m => m.FullName.Length))
        {
            if (normalizedQuestion.Contains(TextAnalysis.Normalize(m.MemberNumber)) || normalizedQuestion.Contains(TextAnalysis.Normalize(m.FullName)))
                return new MemberRef(m.Id, m.FullName, m.MemberNumber, m.Status);
        }
        return null;
    }
}
