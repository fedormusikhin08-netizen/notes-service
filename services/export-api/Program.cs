using System.Net;
using System.Net.Http.Json;
using System.Text;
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

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "export-api" }));

app.MapGet("/export/markdown", async (IHttpClientFactory factory) =>
{
    var notes = await GetNotes(factory, jsonOptions);
    if (notes is null)
    {
        return Results.Problem("notes-api is unavailable", statusCode: 502);
    }

    return Results.Text(BuildMarkdown(notes), "text/markdown; charset=utf-8");
});

app.MapGet("/export/json", async (IHttpClientFactory factory) =>
{
    var notes = await GetNotes(factory, jsonOptions);
    if (notes is null)
    {
        return Results.Problem("notes-api is unavailable", statusCode: 502);
    }

    return Results.Ok(notes);
});

app.MapGet("/export/note/{id:int}", async (int id, IHttpClientFactory factory) =>
{
    var client = factory.CreateClient("notes");

    try
    {
        var note = await client.GetFromJsonAsync<NoteDto>($"/notes/{id}", jsonOptions);
        if (note is null)
        {
            return Results.NotFound();
        }

        return Results.Text(BuildMarkdown(new[] { note }), "text/markdown; charset=utf-8");
    }
    catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
    {
        return Results.NotFound();
    }
    catch (HttpRequestException)
    {
        return Results.Problem("notes-api is unavailable", statusCode: 502);
    }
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

static string BuildMarkdown(IReadOnlyCollection<NoteDto> notes)
{
    var text = new StringBuilder();
    text.AppendLine("# Мои заметки");
    text.AppendLine();
    text.AppendLine($"Всего заметок: {notes.Count}");
    text.AppendLine();

    foreach (var note in notes)
    {
        text.AppendLine($"## {note.Title}");
        text.AppendLine();

        if (note.Tags.Length > 0)
        {
            text.AppendLine($"Теги: {string.Join(", ", note.Tags)}");
        }

        text.AppendLine($"Обновлено: {note.UpdatedAt:yyyy-MM-dd HH:mm}");
        text.AppendLine();
        text.AppendLine(note.Body);
        text.AppendLine();
        text.AppendLine("---");
        text.AppendLine();
    }

    return text.ToString();
}

public record NoteDto(
    int Id,
    string Title,
    string Body,
    string[] Tags,
    DateTime CreatedAt,
    DateTime UpdatedAt);
