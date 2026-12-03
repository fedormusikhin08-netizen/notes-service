using System.Text.Json;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls("http://0.0.0.0:8080");

builder.Services.ConfigureHttpJsonOptions(options =>
{
    options.SerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
});

var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? "Host=localhost;Port=5432;Database=notes;Username=notes;Password=notespass";

builder.Services.AddSingleton(NpgsqlDataSource.Create(connectionString));

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "notes-api" }));

app.MapGet("/notes", async (NpgsqlDataSource db) =>
{
    await using var conn = await db.OpenConnectionAsync();
    const string sql = """
        SELECT id, title, body, tags, created_at, updated_at
        FROM notes
        ORDER BY updated_at DESC, id DESC
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    await using var reader = await cmd.ExecuteReaderAsync();

    var notes = new List<NoteDto>();
    while (await reader.ReadAsync())
    {
        notes.Add(ReadNote(reader));
    }

    return Results.Ok(notes);
});

app.MapGet("/notes/{id:int}", async (int id, NpgsqlDataSource db) =>
{
    await using var conn = await db.OpenConnectionAsync();
    const string sql = """
        SELECT id, title, body, tags, created_at, updated_at
        FROM notes
        WHERE id = @id
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);
    await using var reader = await cmd.ExecuteReaderAsync();

    if (!await reader.ReadAsync())
    {
        return Results.NotFound();
    }

    return Results.Ok(ReadNote(reader));
});

app.MapPost("/notes", async (NoteRequest request, NpgsqlDataSource db) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        return Results.BadRequest(new { error = "title is required" });
    }

    await using var conn = await db.OpenConnectionAsync();
    const string sql = """
        INSERT INTO notes (title, body, tags)
        VALUES (@title, @body, @tags)
        RETURNING id, title, body, tags, created_at, updated_at
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("title", request.Title.Trim());
    cmd.Parameters.AddWithValue("body", request.Body ?? string.Empty);
    cmd.Parameters.AddWithValue("tags", request.Tags ?? Array.Empty<string>());

    await using var reader = await cmd.ExecuteReaderAsync();
    await reader.ReadAsync();

    var note = ReadNote(reader);
    return Results.Created($"/notes/{note.Id}", note);
});

app.MapPut("/notes/{id:int}", async (int id, NoteRequest request, NpgsqlDataSource db) =>
{
    if (string.IsNullOrWhiteSpace(request.Title))
    {
        return Results.BadRequest(new { error = "title is required" });
    }

    await using var conn = await db.OpenConnectionAsync();
    const string sql = """
        UPDATE notes
        SET title = @title,
            body = @body,
            tags = @tags,
            updated_at = now()
        WHERE id = @id
        RETURNING id, title, body, tags, created_at, updated_at
        """;

    await using var cmd = new NpgsqlCommand(sql, conn);
    cmd.Parameters.AddWithValue("id", id);
    cmd.Parameters.AddWithValue("title", request.Title.Trim());
    cmd.Parameters.AddWithValue("body", request.Body ?? string.Empty);
    cmd.Parameters.AddWithValue("tags", request.Tags ?? Array.Empty<string>());

    await using var reader = await cmd.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        return Results.NotFound();
    }

    return Results.Ok(ReadNote(reader));
});

app.MapDelete("/notes/{id:int}", async (int id, NpgsqlDataSource db) =>
{
    await using var conn = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("DELETE FROM notes WHERE id = @id", conn);
    cmd.Parameters.AddWithValue("id", id);

    var deleted = await cmd.ExecuteNonQueryAsync();
    return deleted > 0 ? Results.NoContent() : Results.NotFound();
});

app.Run();

static NoteDto ReadNote(NpgsqlDataReader reader)
{
    return new NoteDto(
        reader.GetInt32(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetFieldValue<string[]>(3),
        reader.GetDateTime(4),
        reader.GetDateTime(5));
}

public record NoteDto(
    int Id,
    string Title,
    string Body,
    string[] Tags,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record NoteRequest(string Title, string? Body, string[]? Tags);
