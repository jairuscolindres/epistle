using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

var builder = WebApplication.CreateBuilder(new WebApplicationOptions { Args = args, WebRootPath = Path.Combine(AppContext.BaseDirectory, "wwwroot") });
Microsoft.AspNetCore.Hosting.StaticWebAssets.StaticWebAssetsLoader.UseStaticWebAssets(builder.Environment, builder.Configuration);
DotEnv.Load(Path.Combine(builder.Environment.ContentRootPath, ".env"));
var dbUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
if (string.IsNullOrWhiteSpace(dbUrl)) {
    var pg = new NpgsqlConnectionStringBuilder {
        Host = Environment.GetEnvironmentVariable("DB_HOST"),
        Port = int.TryParse(Environment.GetEnvironmentVariable("DB_PORT"), out var port) ? port : 5432,
        Database = Environment.GetEnvironmentVariable("DB_NAME") ?? "postgres",
        Username = Environment.GetEnvironmentVariable("DB_USER"),
        Password = Environment.GetEnvironmentVariable("DB_PASSWORD"),
        SslMode = SslMode.Require
    };
    dbUrl = pg.ConnectionString;
}

if (args.Contains("--apply-schema", StringComparer.OrdinalIgnoreCase)) {
    var schemaPath = Path.Combine(builder.Environment.ContentRootPath, "database", "schema.sql");
    var sql = await File.ReadAllTextAsync(schemaPath);
    await using var dataSource = NpgsqlDataSource.Create(dbUrl);
    await using var connection = await dataSource.OpenConnectionAsync();
    await using var command = new NpgsqlCommand(sql, connection);
    await command.ExecuteNonQueryAsync();
    Console.WriteLine("Epistle schema applied successfully.");
    return;
}

builder.Services.AddSingleton(NpgsqlDataSource.Create(dbUrl));
var dbHost = Environment.GetEnvironmentVariable("DB_HOST") ?? "";
var derivedProjectUrl = dbHost.StartsWith("db.", StringComparison.OrdinalIgnoreCase) && dbHost.EndsWith(".supabase.co", StringComparison.OrdinalIgnoreCase) ? "https://" + dbHost[3..] : "";
var supabaseUrl = (Environment.GetEnvironmentVariable("SUPABASE_URL") ?? derivedProjectUrl).TrimEnd('/');
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options => {
    options.MapInboundClaims = false;
    options.Authority = supabaseUrl + "/auth/v1";
    options.Audience = "authenticated";
    options.TokenValidationParameters = new TokenValidationParameters { ValidateIssuer = true, ValidIssuer = supabaseUrl + "/auth/v1", ValidateAudience = true, ValidAudience = "authenticated" };
});
builder.Services.AddAuthorization();
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, ".data-protection-keys")));
var app = builder.Build();
var staticTypes = new Microsoft.AspNetCore.StaticFiles.FileExtensionContentTypeProvider();
staticTypes.Mappings[".pdb"] = "application/octet-stream";
staticTypes.Mappings[".blat"] = "application/octet-stream";
staticTypes.Mappings[".dat"] = "application/octet-stream";
app.UseStaticFiles(new StaticFileOptions { ContentTypeProvider = staticTypes });
app.UseAuthentication();
app.UseAuthorization();
app.MapStaticAssets();
var api = app.MapGroup("/api").RequireAuthorization();

app.MapGet("/api/config", () => Results.Ok(new {
    supabaseUrl,
    supabaseAnonKey = Environment.GetEnvironmentVariable("SUPABASE_ANON_KEY")
})).AllowAnonymous();
app.MapGet("/favicon.ico", () => Results.Redirect("/favicon.svg")).AllowAnonymous();

app.MapGet("/api/health", async (NpgsqlDataSource db, ILogger<Program> log) => {
    try { await using var c = await db.OpenConnectionAsync(); await using var cmd = new NpgsqlCommand("select 1", c); await cmd.ExecuteScalarAsync(); return Results.Ok(new { status = "ok", database = "connected" }); }
    catch (Exception ex) { log.LogError(ex, "Health check database connection failed."); return Results.Problem("Database connection failed.", statusCode: 503); }
}).AllowAnonymous();

api.MapGet("/profile", async (ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var id = OwnerId(principal); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("select id,email,display_name,created_at from public.profiles where id=@id", c); cmd.Parameters.AddWithValue("id", id);
    await using var rd = await cmd.ExecuteReaderAsync(); if (!await rd.ReadAsync()) return Results.NotFound();
    return Results.Ok(new { id = rd.GetGuid(0), email = rd.GetString(1), displayName = rd.IsDBNull(2) ? null : rd.GetString(2), createdAt = rd.GetDateTime(3) });
});

api.MapPut("/profile", async (ProfileUpdate input, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var id = OwnerId(principal); var email = principal.FindFirst("email")?.Value ?? "";
    await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("insert into public.profiles(id,email,display_name) values(@id,@email,@name) on conflict(id) do update set email=excluded.email,display_name=excluded.display_name", c);
    cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("email", email); cmd.Parameters.AddWithValue("name", (object?)input.DisplayName ?? DBNull.Value); await cmd.ExecuteNonQueryAsync();
    return Results.NoContent();
});

api.MapGet("/letters", async (ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var id = OwnerId(principal); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("select id,title,config_json,image_path,bouquet_id,created_at,updated_at from public.letters where user_id=@uid order by updated_at desc", c); cmd.Parameters.AddWithValue("uid", id);
    await using var rd = await cmd.ExecuteReaderAsync(); var rows = new List<object>();
    while (await rd.ReadAsync()) rows.Add(new { id = rd.GetGuid(0), title = rd.GetString(1), config = rd.GetFieldValue<JsonDocument>(2).RootElement, imagePath = rd.IsDBNull(3) ? null : rd.GetString(3), bouquetId = rd.IsDBNull(4) ? (Guid?)null : rd.GetGuid(4), createdAt = rd.GetDateTime(5), updatedAt = rd.GetDateTime(6) });
    return Results.Ok(rows);
});

api.MapPost("/letters", async (LetterSave input, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = OwnerId(principal); var id = Guid.NewGuid();
    await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("insert into public.letters(id,user_id,title,config_json,image_path,bouquet_id) values(@id,@uid,@title,@config,@image,@bouquet) returning created_at,updated_at", c);
    cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", owner); cmd.Parameters.AddWithValue("title", Title(input.Title)); cmd.Parameters.AddWithValue("config", NpgsqlTypes.NpgsqlDbType.Jsonb, JsonSerializer.Serialize(input.Config)); cmd.Parameters.AddWithValue("image", (object?)OwnedPath(input.ImagePath, owner) ?? DBNull.Value); cmd.Parameters.AddWithValue("bouquet", (object?)input.BouquetId ?? DBNull.Value);
    await using var rd = await cmd.ExecuteReaderAsync(); await rd.ReadAsync(); return Results.Ok(new { id, createdAt = rd.GetDateTime(0), updatedAt = rd.GetDateTime(1) });
});

api.MapPut("/letters/{id:guid}", async (Guid id, LetterSave input, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = OwnerId(principal); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("update public.letters set title=@title,config_json=@config,image_path=@image,bouquet_id=@bouquet,updated_at=now() where id=@id and user_id=@uid", c);
    cmd.Parameters.AddWithValue("title", Title(input.Title)); cmd.Parameters.AddWithValue("config", NpgsqlTypes.NpgsqlDbType.Jsonb, JsonSerializer.Serialize(input.Config)); cmd.Parameters.AddWithValue("image", (object?)OwnedPath(input.ImagePath, owner) ?? DBNull.Value); cmd.Parameters.AddWithValue("bouquet", (object?)input.BouquetId ?? DBNull.Value); cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", owner);
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound() : Results.NoContent();
});

api.MapDelete("/letters/{id:guid}", async (Guid id, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    await using var c = await db.OpenConnectionAsync(); await using var cmd = new NpgsqlCommand("delete from public.letters where id=@id and user_id=@uid", c); cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", OwnerId(principal));
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound() : Results.NoContent();
});

api.MapGet("/bouquets", async (string? view, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = Guid.TryParse(principal.FindFirst("sub")?.Value, out var userId) ? userId : Guid.Empty; var publicOnly = view == "community";
    await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("select b.id,b.user_id,b.title,b.config_json,b.image_path,b.is_public,b.is_premade,b.created_at,b.updated_at,coalesce(p.display_name,'A friend') from public.bouquets b left join public.profiles p on p.id=b.user_id where (b.user_id=@uid or b.is_premade=true or (@public=true and b.is_public=true)) and (@public=false or b.is_public=true or b.is_premade=true) order by b.is_premade desc,b.updated_at desc", c);
    cmd.Parameters.AddWithValue("uid", owner); cmd.Parameters.AddWithValue("public", publicOnly); await using var rd = await cmd.ExecuteReaderAsync(); var rows = new List<object>();
    while (await rd.ReadAsync()) rows.Add(new { id = rd.GetGuid(0), userId = rd.IsDBNull(1) ? (Guid?)null : rd.GetGuid(1), title = rd.GetString(2), config = rd.GetFieldValue<JsonDocument>(3).RootElement, imagePath = rd.IsDBNull(4) ? null : rd.GetString(4), isPublic = rd.GetBoolean(5), isPremade = rd.GetBoolean(6), createdAt = rd.GetDateTime(7), updatedAt = rd.GetDateTime(8), creator = rd.GetString(9) });
    return Results.Ok(rows);
}).AllowAnonymous();

api.MapPost("/bouquets", async (BouquetSave input, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = OwnerId(principal); var id = Guid.NewGuid(); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("insert into public.bouquets(id,user_id,title,config_json,image_path,is_public) values(@id,@uid,@title,@config,@image,@public)", c);
    cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", owner); cmd.Parameters.AddWithValue("title", Title(input.Title)); cmd.Parameters.AddWithValue("config", NpgsqlTypes.NpgsqlDbType.Jsonb, JsonSerializer.Serialize(input.Config)); cmd.Parameters.AddWithValue("image", (object?)OwnedPath(input.ImagePath, owner) ?? DBNull.Value); cmd.Parameters.AddWithValue("public", input.IsPublic); await cmd.ExecuteNonQueryAsync();
    return Results.Ok(new { id });
});

api.MapPut("/bouquets/{id:guid}", async (Guid id, BouquetSave input, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = OwnerId(principal); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("update public.bouquets set title=@title,config_json=@config,image_path=@image,is_public=@public,updated_at=now() where id=@id and user_id=@uid and is_premade=false", c);
    cmd.Parameters.AddWithValue("title", Title(input.Title)); cmd.Parameters.AddWithValue("config", NpgsqlTypes.NpgsqlDbType.Jsonb, JsonSerializer.Serialize(input.Config)); cmd.Parameters.AddWithValue("image", (object?)OwnedPath(input.ImagePath, owner) ?? DBNull.Value); cmd.Parameters.AddWithValue("public", input.IsPublic); cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", owner);
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound() : Results.NoContent();
});

api.MapPost("/bouquets/{id:guid}/reuse", async (Guid id, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    var owner = OwnerId(principal); await using var c = await db.OpenConnectionAsync();
    await using var cmd = new NpgsqlCommand("insert into public.bouquets(user_id,title,config_json,is_public) select @uid,title || ' (copy)',config_json,false from public.bouquets where id=@id and (is_public=true or is_premade=true or user_id=@uid) returning id", c); cmd.Parameters.AddWithValue("uid", owner); cmd.Parameters.AddWithValue("id", id); var copied = await cmd.ExecuteScalarAsync();
    return copied is Guid copyId ? Results.Ok(new { id = copyId }) : Results.NotFound();
});

api.MapDelete("/bouquets/{id:guid}", async (Guid id, ClaimsPrincipal principal, NpgsqlDataSource db) => {
    await using var c = await db.OpenConnectionAsync(); await using var cmd = new NpgsqlCommand("delete from public.bouquets where id=@id and user_id=@uid and is_premade=false", c); cmd.Parameters.AddWithValue("id", id); cmd.Parameters.AddWithValue("uid", OwnerId(principal));
    return await cmd.ExecuteNonQueryAsync() == 0 ? Results.NotFound() : Results.NoContent();
});

app.MapFallbackToFile("index.html").AllowAnonymous();
app.Run();

static Guid OwnerId(ClaimsPrincipal user) => Guid.Parse(user.FindFirst("sub")?.Value ?? throw new UnauthorizedAccessException());
static string? OwnedPath(string? path, Guid owner) => string.IsNullOrWhiteSpace(path) ? null : path.StartsWith(owner + "/", StringComparison.Ordinal) && path.Length < 300 ? path : throw new ArgumentException("Artwork path must be inside your own folder.");
static string Title(string? title) => string.IsNullOrWhiteSpace(title) ? "Untitled design" : title.Trim()[..Math.Min(title.Trim().Length, 120)];
record ProfileUpdate(string? DisplayName);
record LetterSave(string? Title, object Config, string? ImagePath, Guid? BouquetId);
record BouquetSave(string? Title, object Config, string? ImagePath, bool IsPublic);

static class DotEnv {
    public static void Load(string path) {
        if (!File.Exists(path)) return;
        foreach (var line in File.ReadAllLines(path)) { var s = line.Trim(); if (s.Length == 0 || s.StartsWith('#')) continue; var i = s.IndexOf('='); if (i < 1) continue; var key = s[..i].Trim(); var val = s[(i + 1)..].Trim().Trim('"', '\''); if (Environment.GetEnvironmentVariable(key) is null) Environment.SetEnvironmentVariable(key, val); }
    }
}
