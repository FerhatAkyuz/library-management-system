using ATLAS.Application.Abstractions;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Application.Intelligence;

public sealed record Recommendation(int BookId, string Title, string Authors, string Category, double Score, string Reason, int AvailableCopies);

/// <summary>
/// Hybrid book recommender, fully local and explainable:
/// content similarity (TF-IDF cosine over title, authors, category and themes) blended with
/// collaborative similarity (cosine over the sets of members who borrowed each title).
/// No external service and no trained model: every score can be traced to real catalog and loan data.
/// </summary>
public sealed class RecommendationService(IAtlasDbContext db)
{
    private const double ContentWeight = 0.55, CollabWeight = 0.45;

    private sealed class Model
    {
        public required List<BookInfo> Books { get; init; }
        public required Dictionary<int, int> IndexById { get; init; }
        public required double[][] Content { get; init; }          // [i][j] cosine
        public required HashSet<int>[] Borrowers { get; init; }    // member ids per book index
        public required Dictionary<int, HashSet<int>> MemberBooks { get; init; }
        public bool HasLoans { get; init; }
    }

    private sealed record BookInfo(int Id, string Title, List<string> Authors, string Category, string Description, int Available, Dictionary<string, double> Vector);

    private async Task<Model> BuildAsync(CancellationToken ct)
    {
        var raw = await db.Books.AsNoTracking().Where(b => !b.IsArchived).OrderBy(b => b.Id).Select(b => new
        {
            b.Id, b.Title, Authors = b.BookAuthors.Select(a => a.Author.FullName).ToList(),
            Category = b.Category != null ? b.Category.Name : "", b.Description,
            Available = b.Copies.Count(c => c.Status == Domain.Enums.CopyStatus.Available)
        }).ToListAsync(ct);

        // term frequencies with field weights (category and author count double: they are strong, deliberate signals)
        var tfs = new List<Dictionary<string, double>>();
        foreach (var b in raw)
        {
            var tf = new Dictionary<string, double>();
            void Add(IEnumerable<string> tokens, double w) { foreach (var t in tokens) tf[t] = tf.GetValueOrDefault(t) + w; }
            Add(TextAnalysis.Tokens(b.Title), 1);
            Add(b.Authors.SelectMany(a => TextAnalysis.Tokens(a)), 2);
            Add(TextAnalysis.Tokens(b.Category), 2);
            Add(TextAnalysis.Tokens(b.Description), 1);
            tfs.Add(tf);
        }
        var df = new Dictionary<string, int>();
        foreach (var tf in tfs) foreach (var t in tf.Keys) df[t] = df.GetValueOrDefault(t) + 1;
        var n = Math.Max(raw.Count, 1);
        var books = new List<BookInfo>();
        for (var i = 0; i < raw.Count; i++)
        {
            var vec = tfs[i].ToDictionary(kv => kv.Key, kv => (1 + Math.Log(kv.Value)) * Math.Log((double)n / df[kv.Key] + 1));
            var norm = Math.Sqrt(vec.Values.Sum(v => v * v));
            if (norm > 0) foreach (var k in vec.Keys.ToList()) vec[k] /= norm;
            books.Add(new BookInfo(raw[i].Id, raw[i].Title, raw[i].Authors, raw[i].Category, raw[i].Description, raw[i].Available, vec));
        }

        var content = new double[books.Count][];
        for (var i = 0; i < books.Count; i++)
        {
            content[i] = new double[books.Count];
            for (var j = 0; j < books.Count; j++)
                content[i][j] = i == j ? 1 : Dot(books[i].Vector, books[j].Vector);
        }

        var indexById = books.Select((b, i) => (b.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var pairs = await db.Loans.AsNoTracking().Select(l => new { l.BookCopy.BookId, l.MemberId }).Distinct().ToListAsync(ct);
        var borrowers = Enumerable.Range(0, books.Count).Select(_ => new HashSet<int>()).ToArray();
        var memberBooks = new Dictionary<int, HashSet<int>>();
        foreach (var p in pairs)
        {
            if (!indexById.TryGetValue(p.BookId, out var idx)) continue;
            borrowers[idx].Add(p.MemberId);
            if (!memberBooks.TryGetValue(p.MemberId, out var set)) memberBooks[p.MemberId] = set = new HashSet<int>();
            set.Add(idx);
        }
        return new Model { Books = books, IndexById = indexById, Content = content, Borrowers = borrowers, MemberBooks = memberBooks, HasLoans = pairs.Count > 0 };
    }

    private static double Dot(Dictionary<string, double> a, Dictionary<string, double> b)
    {
        if (a.Count > b.Count) (a, b) = (b, a);
        double s = 0;
        foreach (var (k, v) in a) if (b.TryGetValue(k, out var w)) s += v * w;
        return s;
    }

    private static (double Score, int CoBorrowers) Hybrid(Model m, int i, int j)
    {
        var co = m.Borrowers[i].Intersect(m.Borrowers[j]).Count();
        var denom = Math.Sqrt((double)m.Borrowers[i].Count * m.Borrowers[j].Count);
        var collab = denom > 0 ? co / denom : 0;
        var score = m.HasLoans ? ContentWeight * m.Content[i][j] + CollabWeight * collab : m.Content[i][j];
        return (score, co);
    }

    private static string Why(Model m, int i, int j, int coBorrowers)
    {
        var a = m.Books[i]; var b = m.Books[j];
        var reasons = new List<string>();
        var sharedAuthor = a.Authors.Intersect(b.Authors, StringComparer.OrdinalIgnoreCase).FirstOrDefault();
        if (sharedAuthor is not null) reasons.Add($"same author ({sharedAuthor})");
        if (a.Category.Length > 0 && a.Category == b.Category) reasons.Add($"same category ({a.Category})");
        var themes = a.Vector.Keys.Intersect(b.Vector.Keys).Where(t => !TextAnalysis.Tokens(a.Category).Contains(t) && !a.Authors.Any(x => TextAnalysis.Tokens(x).Contains(t)))
            .OrderByDescending(t => a.Vector[t] * b.Vector[t]).Take(2).ToList();
        if (themes.Count > 0) reasons.Add("shared themes: " + string.Join(", ", themes));
        if (coBorrowers > 0) reasons.Add($"borrowed together by {coBorrowers} member(s)");
        return reasons.Count == 0 ? "similar profile" : string.Join("; ", reasons);
    }

    private Recommendation ToRecommendation(Model m, int j, double score, string reason) =>
        new(m.Books[j].Id, m.Books[j].Title, string.Join(", ", m.Books[j].Authors), m.Books[j].Category, Math.Round(score * 100, 1), reason, m.Books[j].Available);

    public async Task<List<Recommendation>> SimilarToBookAsync(int bookId, int take = 8, CancellationToken ct = default)
    {
        var m = await BuildAsync(ct);
        if (!m.IndexById.TryGetValue(bookId, out var i)) return [];
        return Enumerable.Range(0, m.Books.Count).Where(j => j != i)
            .Select(j => { var (s, co) = Hybrid(m, i, j); return (j, s, co); })
            .Where(x => x.s > 0).OrderByDescending(x => x.s).Take(take)
            .Select(x => ToRecommendation(m, x.j, x.s, Why(m, i, x.j, x.co))).ToList();
    }

    /// <summary>Recommendations for a member based on their loan history; falls back to popular titles for new members.</summary>
    public async Task<List<Recommendation>> ForMemberAsync(int memberId, int take = 8, CancellationToken ct = default)
    {
        var m = await BuildAsync(ct);
        if (!m.MemberBooks.TryGetValue(memberId, out var read) || read.Count == 0) return await PopularAsync(take, ct);
        var scored = new List<(int J, double S, int Source, int Co)>();
        for (var j = 0; j < m.Books.Count; j++)
        {
            if (read.Contains(j)) continue;
            double sum = 0; var best = (-1.0, read.First(), 0);
            foreach (var i in read)
            {
                var (s, co) = Hybrid(m, i, j);
                sum += s;
                if (s > best.Item1) best = (s, i, co);
            }
            scored.Add((j, sum / read.Count, best.Item2, best.Item3));
        }
        return scored.Where(x => x.S > 0).OrderByDescending(x => x.S).Take(take)
            .Select(x => ToRecommendation(m, x.J, x.S, $"because you borrowed '{m.Books[x.Source].Title}' - " + Why(m, x.Source, x.J, x.Co))).ToList();
    }

    public async Task<List<Recommendation>> PopularAsync(int take = 8, CancellationToken ct = default)
    {
        var rows = await db.Loans.AsNoTracking().GroupBy(l => l.BookCopy.BookId).Select(g => new { BookId = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count).Take(take).ToListAsync(ct);
        var m = await BuildAsync(ct);
        return rows.Where(r => m.IndexById.ContainsKey(r.BookId))
            .Select(r => ToRecommendation(m, m.IndexById[r.BookId], Math.Min(r.Count / 100.0, 1), $"popular: borrowed {r.Count} times")).ToList();
    }
}
