using System.Net.Http.Json;
using System.Text.Json;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:8080");

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

var notesApiUrl = builder.Configuration["NOTES_API_URL"] ?? "http://localhost:8081";
builder.Services.AddHttpClient("notes", client => client.BaseAddress = new Uri(notesApiUrl));

var app = builder.Build();

var jsonOptions = new JsonSerializerOptions
{
    PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
    PropertyNameCaseInsensitive = true
};

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "search-api" }));

app.MapGet("/search", async (string? q, IHttpClientFactory factory) =>
{
    if (string.IsNullOrWhiteSpace(q))
    {
        return Results.BadRequest(new { error = "q is required" });
    }

    var notes = await GetNotes(factory, jsonOptions);
    if (notes is null)
    {
        return Results.Problem("notes-api is unavailable", statusCode: 502);
    }

    var query = q.Trim();
    var items = notes
        .Where(n => Contains(n.Title, query)
                    || Contains(n.Body, query)
                    || n.Tags.Any(t => Contains(t, query)))
        .Select(n => new
        {
            n.Id,
            n.Title,
            snippet = MakeSnippet(n.Body, query),
            n.Tags
        })
        .ToList();

    return Results.Ok(new
    {
        query,
        total = items.Count,
        items
    });
});

app.MapGet("/search/tag/{tag}", async (string tag, IHttpClientFactory factory) =>
{
    var notes = await GetNotes(factory, jsonOptions);
    if (notes is null)
    {
        return Results.Problem("notes-api is unavailable", statusCode: 502);
    }

    var items = notes
        .Where(n => n.Tags.Any(t => string.Equals(t, tag, StringComparison.OrdinalIgnoreCase)))
        .Select(n => new { n.Id, n.Title, n.Tags })
        .ToList();

    return Results.Ok(new
    {
        tag,
        total = items.Count,
        items
    });
});

app.Run();

static async Task<List<NoteDto>?> GetNotes(IHttpClientFactory factory, JsonSerializerOptions options)
{
    var client = factory.CreateClient("notes");

    try
    {
        return await client.GetFromJsonAsync<List<NoteDto>>("/notes", options);
    }
    catch (HttpRequestException)
    {
        return null;
    }
}

static bool Contains(string value, string query)
{
    return value.Contains(query, StringComparison.OrdinalIgnoreCase);
}

static string MakeSnippet(string body, string query)
{
    var index = body.IndexOf(query, StringComparison.OrdinalIgnoreCase);
    if (index < 0)
    {
        return body.Length <= 100 ? body : body[..100] + "…";
    }

    var start = Math.Max(0, index - 30);
    var length = Math.Min(100, body.Length - start);
    var snippet = body.Substring(start, length);

    return (start > 0 ? "…" : "") + snippet + (start + length < body.Length ? "…" : "");
}

public record NoteDto(
    int Id,
    string Title,
    string Body,
    string[] Tags,
    DateTime CreatedAt,
    DateTime UpdatedAt);
