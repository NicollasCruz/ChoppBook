using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using ChoppBook.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ChoppBook.Infrastructure.Services;

public sealed class BookCatalogOptions
{
    public const string SectionName = "BookCatalog";
    public string? GoogleBooksApiKey { get; set; }
}

/// <summary>
/// Pesquisa no Google Books e, se não houver resultados (ou em caso de falha), na Open Library.
/// </summary>
public sealed partial class BookCatalogClient(
    HttpClient http,
    IOptions<BookCatalogOptions> options,
    ILogger<BookCatalogClient> logger) : IBookCatalogClient
{
    public async Task<IReadOnlyList<ExternalBook>> SearchAsync(string query, int maxResults, CancellationToken ct)
    {
        try
        {
            var google = await SearchGoogleAsync(query, maxResults, ct);
            if (google.Count > 0) return google;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Google Books indisponível; usando Open Library.");
        }

        return await SearchOpenLibraryAsync(query, maxResults, ct);
    }

    private async Task<IReadOnlyList<ExternalBook>> SearchGoogleAsync(string query, int maxResults, CancellationToken ct)
    {
        var url = $"https://www.googleapis.com/books/v1/volumes?q={Uri.EscapeDataString(query)}" +
                  $"&maxResults={maxResults}&printType=books";
        if (!string.IsNullOrWhiteSpace(options.Value.GoogleBooksApiKey))
            url += $"&key={Uri.EscapeDataString(options.Value.GoogleBooksApiKey)}";

        using var doc = await http.GetFromJsonAsync<JsonDocument>(url, ct);
        if (doc is null || !doc.RootElement.TryGetProperty("items", out var items)) return [];

        var results = new List<ExternalBook>();
        foreach (var item in items.EnumerateArray())
        {
            if (!item.TryGetProperty("volumeInfo", out var info)) continue;
            var title = GetString(info, "title");
            if (string.IsNullOrWhiteSpace(title)) continue;

            var subtitle = GetString(info, "subtitle");
            var authors = info.TryGetProperty("authors", out var a)
                ? string.Join(", ", a.EnumerateArray().Select(x => x.GetString()).Where(x => !string.IsNullOrWhiteSpace(x)))
                : "";

            string? isbn13 = null, isbn10 = null;
            if (info.TryGetProperty("industryIdentifiers", out var ids))
            {
                foreach (var id in ids.EnumerateArray())
                {
                    var type = GetString(id, "type");
                    if (type == "ISBN_13") isbn13 = GetString(id, "identifier");
                    else if (type == "ISBN_10") isbn10 = GetString(id, "identifier");
                }
            }

            string? cover = null;
            if (info.TryGetProperty("imageLinks", out var images))
                cover = (GetString(images, "thumbnail") ?? GetString(images, "smallThumbnail"))?.Replace("http://", "https://");

            int? pages = info.TryGetProperty("pageCount", out var pc) && pc.TryGetInt32(out var p) && p > 0 ? p : null;

            results.Add(new ExternalBook(
                "google",
                GetString(item, "id"),
                Truncate(string.IsNullOrWhiteSpace(subtitle) ? title : $"{title}: {subtitle}", 300)!,
                Truncate(string.IsNullOrWhiteSpace(authors) ? "Autor desconhecido" : authors, 200)!,
                isbn13 ?? isbn10,
                pages,
                cover,
                Truncate(StripHtml(GetString(info, "description")), 4000)));
        }

        return results;
    }

    private async Task<IReadOnlyList<ExternalBook>> SearchOpenLibraryAsync(string query, int maxResults, CancellationToken ct)
    {
        var url = $"https://openlibrary.org/search.json?q={Uri.EscapeDataString(query)}&limit={maxResults}" +
                  "&fields=key,title,subtitle,author_name,number_of_pages_median,isbn,cover_i";

        using var doc = await http.GetFromJsonAsync<JsonDocument>(url, ct);
        if (doc is null || !doc.RootElement.TryGetProperty("docs", out var docs)) return [];

        var results = new List<ExternalBook>();
        foreach (var d in docs.EnumerateArray())
        {
            var title = GetString(d, "title");
            if (string.IsNullOrWhiteSpace(title)) continue;

            var authors = d.TryGetProperty("author_name", out var a)
                ? string.Join(", ", a.EnumerateArray().Take(3).Select(x => x.GetString()))
                : "Autor desconhecido";
            var isbn = d.TryGetProperty("isbn", out var isbns)
                ? isbns.EnumerateArray().Select(x => x.GetString()).FirstOrDefault(x => x?.Length == 13)
                  ?? isbns.EnumerateArray().Select(x => x.GetString()).FirstOrDefault()
                : null;
            int? pages = d.TryGetProperty("number_of_pages_median", out var pc) && pc.TryGetInt32(out var p) && p > 0 ? p : null;
            var cover = d.TryGetProperty("cover_i", out var c) && c.TryGetInt64(out var coverId)
                ? $"https://covers.openlibrary.org/b/id/{coverId}-M.jpg"
                : null;

            results.Add(new ExternalBook("openlibrary", GetString(d, "key"), Truncate(title, 300)!,
                Truncate(authors, 200)!, isbn, pages, cover, null));
        }

        return results;
    }

    private static string? GetString(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private static string? Truncate(string? value, int max) =>
        value is null ? null : value.Length <= max ? value : value[..(max - 1)] + "…";

    private static string? StripHtml(string? value) =>
        value is null ? null : HtmlTags().Replace(value, " ").Replace("&nbsp;", " ").Trim();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex HtmlTags();
}
