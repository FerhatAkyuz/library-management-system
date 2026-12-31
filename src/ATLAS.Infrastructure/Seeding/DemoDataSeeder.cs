using ATLAS.Domain.Entities;
using ATLAS.Domain.Enums;
using ATLAS.Domain.Services;
using ATLAS.Infrastructure.Persistence;
using ATLAS.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace ATLAS.Infrastructure.Seeding;

/// <summary>
/// Builds a clearly artificial but realistic demo library for presentations: well-known book titles, invented members,
/// six months of loan history (with late returns, fines, payments, waivers), active and overdue loans, reservations,
/// recent activity and overdue notifications. ISBNs are placeholders with the unassigned 999 prefix.
/// Only runs on an empty catalog. Dates are relative to the time of loading.
/// </summary>
public static class DemoDataSeeder
{
    public const string DemoActor = "demo";

    private const string Catalog = """
Tutunamayanlar|Oğuz Atay|Novel|1971|alienation intellectual society modern turkish
Kürk Mantolu Madonna|Sabahattin Ali|Novel|1943|love loneliness berlin turkish
İçimizdeki Şeytan|Sabahattin Ali|Novel|1940|inner conflict society turkish
Kuyucaklı Yusuf|Sabahattin Ali|Novel|1937|village tragedy turkish
İnce Memed|Yaşar Kemal|Novel|1955|rural resistance anatolia turkish
Huzur|Ahmet Hamdi Tanpınar|Novel|1949|istanbul time identity turkish
Saatleri Ayarlama Enstitüsü|Ahmet Hamdi Tanpınar|Novel|1962|satire bureaucracy time turkish
Çalıkuşu|Reşat Nuri Güntekin|Novel|1922|teacher love anatolia turkish
Yaban|Yakup Kadri Karaosmanoğlu|Novel|1932|war village isolation turkish
Aylak Adam|Yusuf Atılgan|Novel|1959|alienation city modern turkish
Fatih-Harbiye|Peyami Safa|Novel|1931|east west culture turkish
Dokuzuncu Hariciye Koğuşu|Peyami Safa|Novel|1930|illness youth turkish
Sinekli Bakkal|Halide Edib Adıvar|Novel|1936|istanbul society tradition turkish
Mai ve Siyah|Halit Ziya Uşaklıgil|Novel|1897|ideals poverty literature turkish
Beyaz Kale|Orhan Pamuk|Novel|1985|identity ottoman doppelganger turkish
Kara Kitap|Orhan Pamuk|Novel|1990|mystery istanbul identity turkish
Benim Adım Kırmızı|Orhan Pamuk|Novel|1998|art miniature murder ottoman turkish
Kar|Orhan Pamuk|Novel|2002|politics poetry snow turkish
Masumiyet Müzesi|Orhan Pamuk|Novel|2008|love obsession istanbul turkish
Sessiz Ev|Orhan Pamuk|Novel|1983|family memory history turkish
Simyacı|Paulo Coelho|Novel|1988|journey destiny spiritual dreams
Yüz Yıllık Yalnızlık|Gabriel García Márquez|Novel|1967|family magic realism solitude
Körlük|José Saramago|Novel|1995|epidemic society allegory
Kör Baykuş|Sadegh Hedayat|Novel|1937|madness dream persian
Suç ve Ceza|Fyodor Dostoyevski|Classics|1866|crime guilt morality russia
Karamazov Kardeşler|Fyodor Dostoyevski|Classics|1880|faith family murder russia
Budala|Fyodor Dostoyevski|Classics|1869|innocence society russia
Yeraltından Notlar|Fyodor Dostoyevski|Classics|1864|alienation consciousness russia
Savaş ve Barış|Lev Tolstoy|Classics|1869|war history family russia
Anna Karenina|Lev Tolstoy|Classics|1877|love society tragedy russia
Don Kişot|Miguel de Cervantes|Classics|1605|satire adventure knight spain
Sefiller|Victor Hugo|Classics|1862|justice poverty redemption france
Notre Dame'ın Kamburu|Victor Hugo|Classics|1831|love cathedral paris
Madame Bovary|Gustave Flaubert|Classics|1856|marriage romance society france
Yabancı|Albert Camus|Classics|1942|absurd existential indifference
Veba|Albert Camus|Classics|1947|epidemic solidarity absurd
Dönüşüm|Franz Kafka|Classics|1915|alienation absurd family
Dava|Franz Kafka|Classics|1925|bureaucracy guilt absurd
Şato|Franz Kafka|Classics|1926|bureaucracy alienation absurd
Bülbülü Öldürmek|Harper Lee|Classics|1960|justice racism childhood
Muhteşem Gatsby|F. Scott Fitzgerald|Classics|1925|wealth love american dream
Gurur ve Önyargı|Jane Austen|Classics|1813|love society marriage england
Jane Eyre|Charlotte Brontë|Classics|1847|love independence england
Uğultulu Tepeler|Emily Brontë|Classics|1847|love revenge moors england
Küçük Prens|Antoine de Saint-Exupéry|Children|1943|friendship childhood wisdom fable
Alice Harikalar Diyarında|Lewis Carroll|Children|1865|fantasy adventure absurd
Moby Dick|Herman Melville|Classics|1851|whale obsession sea adventure
Yaşlı Adam ve Deniz|Ernest Hemingway|Classics|1952|sea struggle dignity
1984|George Orwell|Science Fiction|1949|dystopia surveillance totalitarianism
Hayvan Çiftliği|George Orwell|Classics|1945|satire revolution totalitarianism
Fahrenheit 451|Ray Bradbury|Science Fiction|1953|dystopia censorship books
Dune|Frank Herbert|Science Fiction|1965|desert politics empire ecology
Vakıf|Isaac Asimov|Science Fiction|1951|empire future mathematics
Neuromancer|William Gibson|Science Fiction|1984|cyberpunk hackers artificial intelligence
Cesur Yeni Dünya|Aldous Huxley|Science Fiction|1932|dystopia society technology
Yüzüklerin Efendisi|J. R. R. Tolkien|Fantasy|1954|quest ring epic
Hobbit|J. R. R. Tolkien|Fantasy|1937|quest dragon adventure
Harry Potter ve Felsefe Taşı|J. K. Rowling|Fantasy|1997|wizards school friendship
Narnia Günlükleri: Aslan, Cadı ve Dolap|C. S. Lewis|Fantasy|1950|fantasy children adventure
Taht Oyunları|George R. R. Martin|Fantasy|1996|politics war dragons epic
Pinokyo|Carlo Collodi|Children|1883|puppet adventure honesty
Peter Pan|J. M. Barrie|Children|1911|fantasy childhood adventure
Charlie'nin Çikolata Fabrikası|Roald Dahl|Children|1964|candy imagination children
Matilda|Roald Dahl|Children|1988|school genius children
Heidi|Johanna Spyri|Children|1881|mountains childhood friendship
Momo|Michael Ende|Children|1973|time fantasy society
Bitmeyen Öykü|Michael Ende|Children|1979|fantasy reading imagination
Devlet|Platon|Philosophy|-380|politics justice ideal ancient
Nikomakhos'a Etik|Aristoteles|Philosophy|-340|ethics virtue happiness ancient
Böyle Buyurdu Zerdüşt|Friedrich Nietzsche|Philosophy|1883|will overman morality
Saf Aklın Eleştirisi|Immanuel Kant|Philosophy|1781|reason knowledge metaphysics
Düşünceler|Marcus Aurelius|Philosophy|180|stoicism discipline meditation
Sofie'nin Dünyası|Jostein Gaarder|Philosophy|1991|philosophy history novel
Düşünme Hızlı ve Yavaş|Daniel Kahneman|Psychology|2011|decisions bias thinking
İnsanın Anlam Arayışı|Viktor Frankl|Psychology|1946|meaning survival resilience
Akış|Mihaly Csikszentmihalyi|Psychology|1990|happiness focus creativity
Rüyaların Yorumu|Sigmund Freud|Psychology|1899|dreams unconscious analysis
Zamanın Kısa Tarihi|Stephen Hawking|Science|1988|universe time physics cosmology
Kozmos|Carl Sagan|Science|1980|universe cosmos exploration
Bencil Gen|Richard Dawkins|Science|1976|evolution genes biology
Türlerin Kökeni|Charles Darwin|Science|1859|evolution natural selection biology
Silahlar, Mikroplar ve Çelik|Jared Diamond|History|1997|civilization geography history
Sapiens|Yuval Noah Harari|History|2011|humankind history evolution
Homo Deus|Yuval Noah Harari|History|2015|future technology humankind
Nutuk|Mustafa Kemal Atatürk|History|1927|republic independence war turkey
İstanbul: Hatıralar ve Şehir|Orhan Pamuk|History|2003|istanbul memoir city turkish
Atatürk|Andrew Mango|Biography|1999|republic leader turkey
Steve Jobs|Walter Isaacson|Biography|2011|technology innovation business
Einstein: Hayatı ve Evreni|Walter Isaacson|Biography|2007|physics genius relativity
Leonardo da Vinci|Walter Isaacson|Biography|2017|art science genius
Anne Frank'ın Günlüğü|Anne Frank|Biography|1947|war diary holocaust
Ulusların Zenginliği|Adam Smith|Economics|1776|markets trade wealth
Kapital|Karl Marx|Economics|1867|capitalism labor critique
Freakonomics|Steven D. Levitt, Stephen J. Dubner|Economics|2005|incentives society data
Memleketimden İnsan Manzaraları|Nazım Hikmet|Poetry|1966|epic people turkey turkish
Garip|Orhan Veli Kanık|Poetry|1941|modern simple everyday turkish
Çile|Necip Fazıl Kısakürek|Poetry|1962|faith anguish turkish
Fermat'nın Son Teoremi|Simon Singh|Mathematics|1997|proof history mathematics
Calculus|James Stewart|Mathematics|1987|calculus textbook analysis
Linear Algebra and Its Applications|Gilbert Strang|Mathematics|1976|matrices vectors textbook
Concrete Mathematics|Ronald Graham, Donald Knuth, Oren Patashnik|Mathematics|1989|discrete algorithms analysis
Clean Code|Robert C. Martin|Software Engineering|2008|readability craftsmanship refactoring
Clean Architecture|Robert C. Martin|Software Engineering|2017|architecture design layers
The Pragmatic Programmer|Andrew Hunt, David Thomas|Software Engineering|1999|craftsmanship practices career
Design Patterns|Erich Gamma, Richard Helm, Ralph Johnson, John Vlissides|Software Engineering|1994|patterns object oriented design
Refactoring|Martin Fowler|Software Engineering|1999|refactoring code quality
Domain-Driven Design|Eric Evans|Software Engineering|2003|modeling architecture domain
Code Complete|Steve McConnell|Software Engineering|1993|construction practices quality
The Mythical Man-Month|Frederick P. Brooks Jr.|Software Engineering|1975|projects management teams
Working Effectively with Legacy Code|Michael Feathers|Software Engineering|2004|legacy testing refactoring
Head First Design Patterns|Eric Freeman, Elisabeth Robson|Software Engineering|2004|patterns object oriented design
Effective Java|Joshua Bloch|Software Engineering|2001|java practices api design
C# in Depth|Jon Skeet|Software Engineering|2008|csharp language dotnet
Designing Data-Intensive Applications|Martin Kleppmann|Software Engineering|2017|databases distributed systems scalability
Continuous Delivery|Jez Humble, David Farley|Software Engineering|2010|devops pipelines deployment
The Phoenix Project|Gene Kim, Kevin Behr, George Spafford|Software Engineering|2013|devops it management novel
Accelerate|Nicole Forsgren, Jez Humble, Gene Kim|Software Engineering|2018|devops metrics performance
Introduction to Algorithms|Thomas H. Cormen, Charles E. Leiserson, Ronald L. Rivest, Clifford Stein|Computer Science|1990|algorithms data structures analysis
Operating System Concepts|Abraham Silberschatz, Peter Baer Galvin, Greg Gagne|Computer Science|1983|operating systems processes memory
Database System Concepts|Abraham Silberschatz, Henry F. Korth, S. Sudarshan|Computer Science|1986|databases sql transactions
Computer Networking: A Top-Down Approach|James F. Kurose, Keith W. Ross|Computer Science|2000|networks protocols internet
Structure and Interpretation of Computer Programs|Harold Abelson, Gerald Jay Sussman|Computer Science|1985|programming abstraction scheme
Artificial Intelligence: A Modern Approach|Stuart Russell, Peter Norvig|Computer Science|1995|artificial intelligence agents learning
Computer Organization and Design|David A. Patterson, John L. Hennessy|Computer Science|1993|architecture hardware processors
Compilers: Principles, Techniques, and Tools|Alfred V. Aho, Monica S. Lam, Ravi Sethi, Jeffrey D. Ullman|Computer Science|1986|compilers parsing languages
The C Programming Language|Brian W. Kernighan, Dennis M. Ritchie|Computer Science|1978|programming c language systems
Pattern Recognition and Machine Learning|Christopher M. Bishop|Computer Science|2006|machine learning statistics artificial intelligence
Deep Learning|Ian Goodfellow, Yoshua Bengio, Aaron Courville|Computer Science|2016|neural networks machine learning artificial intelligence
""";

    private static readonly string[] FirstNames =
    [
        "Ahmet", "Mehmet", "Mustafa", "Ali", "Hasan", "Hüseyin", "İbrahim", "Emre", "Can", "Burak", "Kaan", "Berk", "Arda", "Efe", "Yusuf", "Eren", "Onur", "Tolga", "Serkan", "Barış",
        "Ayşe", "Fatma", "Zeynep", "Elif", "Merve", "Selin", "Ece", "Deniz", "Büşra", "Esra", "Gizem", "Seda", "Defne", "Melis", "Naz", "İrem", "Beyza", "Rabia", "Sude", "Yağmur"
    ];

    private static readonly string[] LastNames =
    [
        "Yılmaz", "Kaya", "Demir", "Şahin", "Çelik", "Yıldız", "Yıldırım", "Öztürk", "Aydın", "Özdemir", "Arslan", "Doğan", "Kılıç", "Aslan", "Çetin", "Kara", "Koç", "Kurt", "Özkan", "Şimşek",
        "Polat", "Erdoğan", "Güneş", "Aksoy", "Acar", "Tekin", "Korkmaz", "Bulut", "Çakır", "Türk"
    ];

    private static readonly string[] Publishers = ["Demo Publishing", "Atlas Press", "Bosphorus House", "Campus Editions", "Northwind Books"];

    private sealed record Entry(string Title, string Author, string Category, int Year, string Tags);

    private static List<Entry> ParseCatalog() => Catalog
        .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(l => l.Split('|'))
        .Select(p => new Entry(p[0], p[1], p[2], int.Parse(p[3]), p[4]))
        .ToList();

    public static async Task<bool> SeedAsync(AtlasDbContext db, DateTime nowUtc, CancellationToken ct = default)
    {
        if (await db.Books.AnyAsync(ct)) return false;
        var admin = await db.Users.OrderBy(u => u.Id).FirstOrDefaultAsync(ct)
                    ?? throw new InvalidOperationException("Create the initial administrator before loading demo data.");
        var rnd = new Random(2026);
        var entries = ParseCatalog();

        // ---- catalog
        var categories = entries.Select(e => e.Category).Distinct().ToDictionary(n => n, n => new Category { Name = n });
        var authors = entries.SelectMany(e => e.Author.Split(", ")).Distinct().ToDictionary(n => n, n => new Author { FullName = n });
        var publishers = Publishers.Select(n => new Publisher { Name = n }).ToList();
        db.Categories.AddRange(categories.Values);
        db.Authors.AddRange(authors.Values);
        db.Publishers.AddRange(publishers);

        // Popularity rank: shuffled so popular titles are spread over categories.
        var rank = Enumerable.Range(0, entries.Count).OrderBy(_ => rnd.Next()).ToArray();
        var books = new List<Book>();
        var bookOf = new Dictionary<BookCopy, int>();
        var popularity = new List<double>();
        for (var i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            var book = new Book
            {
                Title = e.Title, Isbn = PlaceholderIsbn(i), PublicationYear = e.Year >= 1000 ? e.Year : null,
                Category = categories[e.Category], Publisher = publishers[i % publishers.Count],
                Description = $"Themes: {e.Tags}. Demo record for presentation purposes."
            };
            foreach (var a in e.Author.Split(", ")) book.BookAuthors.Add(new BookAuthor { Author = authors[a] });
            var copies = 1 + (rank[i] < 25 ? 3 : rank[i] < 70 ? 2 : 1) + rnd.Next(2);
            for (var c = 1; c <= copies; c++)
            {
                var copy = new BookCopy { Barcode = $"D{i + 1:D3}-{c:D2}", ShelfLocation = $"{(char)('A' + i % 8)}-{1 + i % 12}", Status = CopyStatus.Available };
                book.Copies.Add(copy); bookOf[copy] = i;
            }
            books.Add(book);
            popularity.Add(1.0 / Math.Pow(rank[i] + 1, 0.75));
        }
        db.Books.AddRange(books);

        // ---- members (unique name combinations)
        var members = new List<Member>();
        var usedNames = new HashSet<string>();
        while (members.Count < 150)
        {
            var name = $"{FirstNames[rnd.Next(FirstNames.Length)]} {LastNames[rnd.Next(LastNames.Length)]}";
            if (!usedNames.Add(name)) continue;
            var n = members.Count + 1;
            members.Add(new Member
            {
                MemberNumber = $"M{n:D5}", FullName = name, Email = $"demo.member{n}@example.com",
                Phone = $"0500 {rnd.Next(100, 999)} {rnd.Next(1000, 9999)}", Address = "Demo campus address",
                Status = MemberStatus.Active, RegisteredAtUtc = nowUtc.AddDays(-rnd.Next(60, 700))
            });
        }
        // A few non-active members for realistic filters.
        for (var i = 0; i < 4; i++) members[members.Count - 1 - i].Status = MemberStatus.Suspended;
        members[^5].Status = MemberStatus.Closed;
        db.Members.AddRange(members);
        await db.SaveChangesAsync(ct);

        var activeMembers = members.Where(m => m.Status == MemberStatus.Active).ToList();
        // Members with index % 7 == 0 are "chronically late" so the risk analysis has real signal to show.
        bool Chronic(Member m) => (int.Parse(m.MemberNumber[1..]) % 7) == 0;
        var memberWeights = activeMembers.Select((m, i) => 1.0 / Math.Pow(i + 1, 0.35)).ToList();

        var allCopies = books.SelectMany(b => b.Copies).ToList();
        var copyWeight = allCopies.Select(c => popularity[bookOf[c]]).ToList();
        var timelines = allCopies.ToDictionary(c => c, _ => new List<(DateTime Start, DateTime End)>());

        T Pick<T>(IList<T> items, IList<double> weights)
        {
            var total = weights.Sum(); var r = rnd.NextDouble() * total;
            for (var i = 0; i < items.Count; i++) { r -= weights[i]; if (r <= 0) return items[i]; }
            return items[^1];
        }

        bool Free(BookCopy c, DateTime s, DateTime e) => timelines[c].All(t => e < t.Start || s > t.End);

        // ---- history: returned loans
        var history = new List<Loan>();
        var attempts = 0;
        while (history.Count < 700 && attempts++ < 40000)
        {
            var copy = Pick(allCopies, copyWeight);
            var member = Pick(activeMembers, memberWeights);
            var loaned = nowUtc.Date.AddDays(-rnd.Next(4, 185)).AddHours(8 + rnd.Next(10));
            var late = rnd.NextDouble() < (Chronic(member) ? 0.55 : 0.10);
            var days = late ? 15 + rnd.Next(1, 19) : 1 + rnd.Next(14);
            var returned = loaned.AddDays(days).AddHours(rnd.Next(-3, 4));
            if (returned >= nowUtc.AddDays(-1) || !Free(copy, loaned, returned)) continue;
            timelines[copy].Add((loaned, returned));
            var loan = new Loan { BookCopy = copy, Member = member, LoanedAtUtc = loaned, DueAtUtc = loaned.AddDays(14), ReturnedAtUtc = returned, IssuedByUserId = admin.Id, ReturnedByUserId = admin.Id };
            history.Add(loan);
            db.Loans.Add(loan);
        }

        // ---- active loans: 16 overdue, 12 due within 3 days, the rest comfortably in the future
        var activeLoans = new List<Loan>();
        var perMember = new Dictionary<Member, int>();
        var chronicPool = activeMembers.Where(Chronic).OrderBy(_ => rnd.Next()).ToList();
        var normalPool = activeMembers.Where(m => !Chronic(m)).OrderBy(_ => rnd.Next()).ToList();
        for (var i = 0; i < 58; i++)
        {
            var overdue = i < 16; var dueSoon = !overdue && i < 28;
            var member = overdue && chronicPool.Count > i ? chronicPool[i] : normalPool[i % normalPool.Count];
            if (perMember.GetValueOrDefault(member) >= 4) continue;
            var loaned = overdue ? nowUtc.AddDays(-rnd.Next(16, 45)) : dueSoon ? nowUtc.AddDays(-rnd.Next(11, 14)) : nowUtc.AddDays(-rnd.Next(0, 10));
            BookCopy? copy = null;
            for (var t = 0; t < 60 && copy is null; t++)
            {
                var c = Pick(allCopies, copyWeight);
                if (Free(c, loaned, nowUtc.AddDays(1))) copy = c;
            }
            if (copy is null) continue;
            timelines[copy].Add((loaned, nowUtc.AddDays(60)));
            perMember[member] = perMember.GetValueOrDefault(member) + 1;
            var loan = new Loan { BookCopy = copy, Member = member, LoanedAtUtc = loaned, DueAtUtc = loaned.AddDays(14), IssuedByUserId = admin.Id, RenewalCount = rnd.Next(0, 5) == 0 ? 1 : 0 };
            copy.Status = CopyStatus.OnLoan;
            activeLoans.Add(loan);
            db.Loans.Add(loan);
        }

        // Lost / damaged copies that are not on loan.
        foreach (var c in allCopies.Where(c => c.Status == CopyStatus.Available).OrderBy(_ => rnd.Next()).Take(6))
            c.Status = rnd.Next(2) == 0 ? CopyStatus.Lost : CopyStatus.Damaged;
        await db.SaveChangesAsync(ct);

        // ---- fines for late returns (decimal, capped), with payments / waivers
        foreach (var l in history.Where(l => l.ReturnedAtUtc > l.DueAtUtc))
        {
            var amount = FineCalculator.Calculate(l.DueAtUtc, l.ReturnedAtUtc!.Value, 0.50m, 0, 50m);
            if (amount <= 0) continue;
            var ageDays = (nowUtc - l.ReturnedAtUtc.Value).TotalDays;
            var roll = rnd.NextDouble();
            var fine = new Fine { Loan = l, MemberId = l.MemberId, Amount = amount, Reason = $"Late return of '{books[bookOf[l.BookCopy]].Title}'." };
            if (ageDays > 20 && roll < 0.60) { fine.Status = FineStatus.Paid; fine.Payments.Add(Payment(fine, amount, l.ReturnedAtUtc.Value.AddDays(rnd.Next(0, 6)))); }
            else if (ageDays > 20 && roll < 0.68) { fine.Status = FineStatus.Waived; fine.WaivedByUserId = admin.Id; fine.WaiverReason = "Demo: waived by librarian."; }
            else if (roll < 0.80 && amount >= 2m) { var part = Math.Round(amount / 2, 2); fine.Status = FineStatus.PartiallyPaid; fine.Payments.Add(Payment(fine, part, l.ReturnedAtUtc.Value.AddDays(1))); }
            else fine.Status = FineStatus.Unpaid;
            db.Fines.Add(fine);
        }

        FinePayment Payment(Fine f, decimal amount, DateTime at) =>
            new() { Fine = f, Amount = amount, Method = rnd.Next(2) == 0 ? PaymentMethod.Cash : PaymentMethod.Card, PaidAtUtc = at, ReceivedByUserId = admin.Id };

        // ---- reservations: queues on titles whose copies are all out, plus some history
        var fullyOut = books.Where(b => b.Copies.Count(c => c.Status != CopyStatus.Lost && c.Status != CopyStatus.Damaged) > 0
                                       && b.Copies.All(c => c.Status is CopyStatus.OnLoan or CopyStatus.Lost or CopyStatus.Damaged)).Take(10).ToList();
        foreach (var b in fullyOut)
        {
            var holders = activeLoans.Where(l => bookOf[l.BookCopy] == books.IndexOf(b)).Select(l => l.MemberId).ToHashSet();
            var queue = activeMembers.Where(m => !holders.Contains(m.Id)).OrderBy(_ => rnd.Next()).Take(1 + rnd.Next(3)).ToList();
            var t = nowUtc.AddDays(-rnd.Next(1, 6));
            foreach (var m in queue) { db.Reservations.Add(new Reservation { Book = b, Member = m, ReservedAtUtc = t, Status = ReservationStatus.Pending }); t = t.AddHours(5); }
        }
        var statuses = new[] { ReservationStatus.Fulfilled, ReservationStatus.Cancelled, ReservationStatus.Expired, ReservationStatus.Fulfilled };
        for (var i = 0; i < 12; i++)
            db.Reservations.Add(new Reservation { Book = books[rnd.Next(books.Count)], Member = activeMembers[rnd.Next(activeMembers.Count)], ReservedAtUtc = nowUtc.AddDays(-rnd.Next(10, 120)), ExpiresAtUtc = nowUtc.AddDays(-rnd.Next(5, 9)), Status = statuses[i % statuses.Length] });

        await db.SaveChangesAsync(ct);

        // ---- recent activity (audit) and overdue notifications derived from the data above
        var events = history.Where(l => l.ReturnedAtUtc > nowUtc.AddDays(-4)).Select(l => (At: l.ReturnedAtUtc!.Value, Action: "LoanReturned", L: l))
            .Concat(activeLoans.Where(l => l.LoanedAtUtc > nowUtc.AddDays(-4)).Select(l => (At: l.LoanedAtUtc, Action: "LoanCreated", L: l)))
            .OrderByDescending(x => x.At).Take(30).ToList();
        foreach (var ev in events)
            db.AuditLogs.Add(new AuditLog
            {
                UserId = admin.Id, Username = DemoActor, Action = ev.Action, EntityType = "Loan", EntityId = ev.L.Id.ToString(), OccurredAtUtc = ev.At,
                Details = $"{ev.L.BookCopy.Barcode} '{books[bookOf[ev.L.BookCopy]].Title}' {(ev.Action == "LoanReturned" ? "returned by" : "to")} {ev.L.Member.MemberNumber}."
            });
        foreach (var l in activeLoans.Where(l => l.DueAtUtc < nowUtc))
            db.Notifications.Add(new Notification
            {
                Type = NotificationType.Overdue, Title = "Overdue loan", IsRead = rnd.Next(3) == 0,
                Message = $"'{books[bookOf[l.BookCopy]].Title}' borrowed by {l.Member.FullName} was due {l.DueAtUtc:yyyy-MM-dd}. [loan:{l.Id}]"
            });
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Removes the library data (catalog, members, loans, fines, reservations, notifications, demo activity). Users, roles and settings stay.</summary>
    public static async Task ResetAsync(AtlasDbContext db, CancellationToken ct = default)
    {
        await db.FinePayments.ExecuteDeleteAsync(ct);
        await db.Fines.ExecuteDeleteAsync(ct);
        await db.Reservations.ExecuteDeleteAsync(ct);
        await db.Loans.ExecuteDeleteAsync(ct);
        await db.BookAuthors.ExecuteDeleteAsync(ct);
        await db.BookCopies.ExecuteDeleteAsync(ct);
        await db.Books.ExecuteDeleteAsync(ct);
        await db.Authors.ExecuteDeleteAsync(ct);
        await db.Categories.ExecuteDeleteAsync(ct);
        await db.Publishers.ExecuteDeleteAsync(ct);
        await db.Members.ExecuteDeleteAsync(ct);
        await db.Notifications.ExecuteDeleteAsync(ct);
        await db.AuditLogs.Where(a => a.Username == DemoActor).ExecuteDeleteAsync(ct);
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

    /// <summary>Valid-format ISBN-13 with the unassigned 999 prefix so it can never collide with a real book.</summary>
    private static string PlaceholderIsbn(int index)
    {
        var body = $"999{index + 1:D9}";
        var sum = 0;
        for (var i = 0; i < 12; i++) sum += (body[i] - '0') * (i % 2 == 0 ? 1 : 3);
        return body + ((10 - sum % 10) % 10);
    }
}
