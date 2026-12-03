using ChoppBook.Domain.Common;
using ChoppBook.Domain.Entities;
using ChoppBook.Domain.Enums;
using ChoppBook.Domain.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ChoppBook.Infrastructure.Persistence;

/// <summary>
/// Dados de demonstração para desenvolvimento: seis membros, catálogo de livros, três seleções
/// finalizadas (com votos e resultados reais) e uma seleção em andamento.
/// Executa apenas quando o banco não possui usuários.
/// </summary>
public sealed class DbSeeder(AppDbContext db, UserManager<User> userManager, ILogger<DbSeeder> logger)
{
    private sealed class SeededRandom(int seed) : IRandomSource
    {
        private readonly Random _random = new(seed);
        public int Next(int maxExclusive) => _random.Next(maxExclusive);
    }

    private static readonly (string Name, string Email, UserRole Role, bool CanCreate)[] Members =
    [
        ("Ana Souza", "ana@choppbook.dev", UserRole.Admin, true),
        ("Bruno Lima", "bruno@choppbook.dev", UserRole.Member, true),
        ("Carla Mendes", "carla@choppbook.dev", UserRole.Member, false),
        ("Diego Rocha", "diego@choppbook.dev", UserRole.Member, false),
        ("Elisa Prado", "elisa@choppbook.dev", UserRole.Member, false),
        ("Felipe Costa", "felipe@choppbook.dev", UserRole.Member, false)
    ];

    private static readonly (string Title, string Author, int Pages, string Synopsis)[] Catalog =
    [
        ("Dom Casmurro", "Machado de Assis", 256, "Bentinho revisita a juventude e o ciúme que marcou seu casamento com Capitu."),
        ("Memórias Póstumas de Brás Cubas", "Machado de Assis", 240, "Um defunto autor narra, com ironia, a própria vida."),
        ("O Alquimista", "Paulo Coelho", 208, "Um jovem pastor parte em busca de um tesouro e encontra sua lenda pessoal."),
        ("Capitães da Areia", "Jorge Amado", 280, "A vida de um grupo de meninos de rua em Salvador."),
        ("Torto Arado", "Itamar Vieira Junior", 264, "Duas irmãs, um acidente e a luta pela terra no sertão baiano."),
        ("O Grande Gatsby", "F. Scott Fitzgerald", 256, "Excessos e ilusões na Nova York dos anos 1920."),
        ("Fahrenheit 451", "Ray Bradbury", 216, "Um bombeiro encarregado de queimar livros começa a questionar seu papel."),
        ("O Apanhador no Campo de Centeio", "J. D. Salinger", 256, "Três dias na vida de Holden Caulfield em Nova York."),
        ("Laranja Mecânica", "Anthony Burgess", 224, "Violência, livre-arbítrio e condicionamento em um futuro distópico."),
        ("Quarto de Despejo", "Carolina Maria de Jesus", 200, "O diário de uma catadora de papel na favela do Canindé."),
        ("O Cortiço", "Aluísio Azevedo", 272, "A vida coletiva e as tensões sociais em um cortiço do Rio de Janeiro."),
        ("Não Me Abandone Jamais", "Kazuo Ishiguro", 288, "Amizade e memória entre alunos de um internato inglês peculiar."),
        ("Admirável Mundo Novo", "Aldous Huxley", 312, "Uma sociedade planejada para a felicidade a qualquer custo."),
        ("Ensaio sobre a Cegueira", "José Saramago", 312, "Uma epidemia de cegueira branca expõe o melhor e o pior das pessoas."),
        ("Klara e o Sol", "Kazuo Ishiguro", 304, "Uma amiga artificial observa o mundo e a família que a acolhe."),
        ("A Revolução dos Bichos", "George Orwell", 152, "Os animais de uma granja se rebelam contra os humanos."),
        ("O Sol na Cabeça", "Geovani Martins", 208, "Contos sobre a juventude nas favelas cariocas."),
        ("A Vegetariana", "Han Kang", 256, "A decisão de uma mulher de parar de comer carne abala sua família."),
        ("Pedro Páramo", "Juan Rulfo", 208, "Um homem viaja a Comala em busca do pai e encontra um povoado de vozes."),
        ("O Avesso da Pele", "Jeferson Tenório", 192, "Um filho reconstrói a história do pai, professor morto em uma abordagem policial.")
    ];

    public async Task SeedAsync(string? demoPassword, CancellationToken ct = default)
    {
        if (await db.Users.AnyAsync(ct)) return;

        if (string.IsNullOrWhiteSpace(demoPassword))
        {
            logger.LogWarning("Seed:DemoPassword não configurado; dados de demonstração não foram criados.");
            return;
        }

        logger.LogInformation("Criando dados de demonstração do ChoppBook...");

        var baseDate = new DateTime(2026, 8, 1, 12, 0, 0, DateTimeKind.Utc);

        db.ClubSettings.Add(new ClubSettings
        {
            ClubName = "ChoppBook",
            DefaultMinPages = 200,
            DefaultMaxPages = 300,
            UpdatedAt = baseDate,
            SelectionLock = Guid.NewGuid()
        });

        var users = new List<User>();
        foreach (var (name, email, role, canCreate) in Members)
        {
            var user = new User
            {
                Id = Guid.NewGuid(),
                Name = name,
                Email = email,
                UserName = email,
                EmailConfirmed = true,
                Role = role,
                CanCreateSelections = canCreate,
                IsActive = true,
                CreatedAt = baseDate
            };
            var result = await userManager.CreateAsync(user, demoPassword);
            if (!result.Succeeded)
                throw new InvalidOperationException("Falha ao criar usuário de demonstração: " +
                                                    string.Join("; ", result.Errors.Select(e => e.Description)));
            users.Add(user);
        }

        var books = Catalog
            .Select(c => Book.Create(c.Title, c.Author, c.Pages, null, null, c.Synopsis, baseDate))
            .ToDictionary(b => b.Title);
        db.Books.AddRange(books.Values);

        var ana = users[0]; var bruno = users[1]; var carla = users[2];
        var diego = users[3]; var elisa = users[4]; var felipe = users[5];

        // Setembro: todos participam; "Torto Arado" é indicado por duas pessoas (consolidação).
        AddFinishedSelection("Leitura de Setembro", 9, 2026, ana, users, 150, 350, new()
        {
            [ana] = ["Dom Casmurro", "Torto Arado", "Fahrenheit 451"],
            [bruno] = ["O Alquimista", "Capitães da Areia", "Laranja Mecânica"],
            [carla] = ["Torto Arado", "Quarto de Despejo", "O Grande Gatsby"],
            [diego] = ["Ensaio sobre a Cegueira", "Admirável Mundo Novo", "O Cortiço"],
            [elisa] = ["Não Me Abandone Jamais", "A Vegetariana", "Pedro Páramo"],
            [felipe] = ["O Apanhador no Campo de Centeio", "Memórias Póstumas de Brás Cubas", "O Sol na Cabeça"]
        }, new DateTime(2026, 9, 1, 12, 0, 0, DateTimeKind.Utc), seed: 9, favorite: "Torto Arado");

        AddFinishedSelection("Leitura de Outubro", 10, 2026, bruno, [ana, bruno, carla, diego, elisa], 200, 300, new()
        {
            [ana] = ["Memórias Póstumas de Brás Cubas", "Não Me Abandone Jamais", "O Grande Gatsby"],
            [bruno] = ["Fahrenheit 451", "Laranja Mecânica", "O Cortiço"],
            [carla] = ["Quarto de Despejo", "A Vegetariana", "Pedro Páramo"],
            [diego] = ["O Apanhador no Campo de Centeio", "Capitães da Areia", "O Alquimista"],
            [elisa] = ["Dom Casmurro", "O Sol na Cabeça", "Memórias Póstumas de Brás Cubas"]
        }, new DateTime(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc), seed: 10, favorite: "Não Me Abandone Jamais");

        AddFinishedSelection("Leitura de Novembro", 11, 2026, ana, users, 200, 300, new()
        {
            [ana] = ["Capitães da Areia", "O Cortiço", "A Vegetariana"],
            [bruno] = ["Pedro Páramo", "O Alquimista", "O Grande Gatsby"],
            [carla] = ["Laranja Mecânica", "Não Me Abandone Jamais", "Dom Casmurro"],
            [diego] = ["Quarto de Despejo", "O Sol na Cabeça", "Fahrenheit 451"],
            [elisa] = ["O Apanhador no Campo de Centeio", "Capitães da Areia", "Memórias Póstumas de Brás Cubas"],
            [felipe] = ["Torto Arado", "O Grande Gatsby", "Fahrenheit 451"]
        }, new DateTime(2026, 11, 1, 12, 0, 0, DateTimeKind.Utc), seed: 11, favorite: "Capitães da Areia");

        // Avaliações dos livros lidos (setembro a novembro), em ordem: Ana, Bruno, Carla, Diego, Elisa, Felipe.
        // 0 = não avaliou. Gera notas gerais diferentes para o ranking de demonstração.
        (int[] Ratings, string?[] Comments)[] reviewPlan =
        [
            ([5, 4, 5, 4, 5, 4], ["Prosa linda e dura ao mesmo tempo. Bibiana e Belonísia ficam com a gente.", null,
                "Melhor leitura do ano até agora!", null, null, "Demorei para engatar, mas o final compensa."]),
            ([4, 3, 4, 3, 5, 0], [null, "Bonito, mas lento demais para o meu gosto.", null, null,
                "Chorei no último capítulo. Precisamos de mais Ishiguro!", null]),
            ([4, 5, 4, 5, 4, 0], [null, "Jorge Amado no auge: Salvador viva em cada página.", null,
                "Pedro Bala é inesquecível.", null, null])
        ];
        var readSelections = db.BookSelections.Local
            .Where(s => s.WinnerBookId != null)
            .OrderBy(s => s.ReferenceYear).ThenBy(s => s.ReferenceMonth)
            .ToList();
        for (var i = 0; i < readSelections.Count && i < reviewPlan.Length; i++)
        {
            var when = new DateTime(readSelections[i].ReferenceYear, readSelections[i].ReferenceMonth, 25, 20, 0, 0,
                DateTimeKind.Utc);
            for (var u = 0; u < users.Count; u++)
            {
                if (reviewPlan[i].Ratings[u] == 0) continue;
                db.BookReviews.Add(BookReview.Create(readSelections[i].WinnerBookId!.Value, users[u].Id,
                    reviewPlan[i].Ratings[u], reviewPlan[i].Comments[u], when.AddHours(u)));
            }
        }

        // Seleção em andamento: três membros já indicaram; Ana, Elisa e Felipe ainda não.
        var december = BookSelection.Create("Leitura de Dezembro", 12, 2026, 200, 300, users.Select(u => u.Id).ToList(),
            ana.Id, null, null, "Clima de fim de ano: que tal algo para ler nas férias?",
            new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));
        AttachParticipants(december, users);
        Nominate(december, bruno, ["O Alquimista", "A Vegetariana", "Laranja Mecânica"], books,
            new DateTime(2026, 12, 1, 15, 0, 0, DateTimeKind.Utc));
        Nominate(december, carla, ["Pedro Páramo", "O Sol na Cabeça", "Dom Casmurro"], books,
            new DateTime(2026, 12, 1, 18, 0, 0, DateTimeKind.Utc));
        Nominate(december, diego, ["O Cortiço", "Não Me Abandone Jamais", "Fahrenheit 451"], books,
            new DateTime(2026, 12, 2, 9, 0, 0, DateTimeKind.Utc));
        db.BookSelections.Add(december);

        await db.SaveChangesAsync(ct);
        logger.LogInformation("Dados de demonstração criados.");

        void AddFinishedSelection(string title, int month, int year, User creator, List<User> participants,
            int minPages, int maxPages, Dictionary<User, string[]> nominations, DateTime start, int seed, string favorite)
        {
            var selection = BookSelection.Create(title, month, year, minPages, maxPages,
                participants.Select(p => p.Id).ToList(), creator.Id, null, null, null, start);
            AttachParticipants(selection, users);

            var t = start.AddHours(2);
            foreach (var (user, titles) in nominations)
            {
                Nominate(selection, user, titles, books, t);
                t = t.AddHours(5);
            }

            selection.StartVoting(t);
            t = t.AddHours(3);

            foreach (var user in participants)
            {
                // Preferências determinísticas: o "favorito" do mês vem primeiro (quando elegível), o resto varia.
                var ballot = selection.GetVotingOptions()
                    .Where(o => !o.NominatorIds.Contains(user.Id))
                    .OrderBy(o => o.Book.Title == favorite ? 0 : 1)
                    .ThenBy(o => StableHash(user.Name + o.Book.Title))
                    .Take(3)
                    .Select((o, i) => new BallotEntry(o.Book.Id, i + 1))
                    .ToList();
                selection.SubmitBallot(user.Id, ballot, t);
                t = t.AddHours(4);
            }

            selection.Finish(new SeededRandom(seed), t);
            selection.WinnerBook = books.Values.First(b => b.Id == selection.WinnerBookId);
            db.BookSelections.Add(selection);
        }
    }

    private static void AttachParticipants(BookSelection selection, List<User> users)
    {
        foreach (var p in selection.Participants) p.User = users.First(u => u.Id == p.UserId);
    }

    private static void Nominate(BookSelection selection, User user, string[] titles, Dictionary<string, Book> books,
        DateTime when) =>
        selection.ReplaceNominations(user.Id, titles.Select(t => new NominationInput(books[t], null)).ToList(), when);

    private static int StableHash(string value)
    {
        unchecked
        {
            var hash = 23;
            foreach (var c in value) hash = hash * 31 + c;
            return hash;
        }
    }
}
