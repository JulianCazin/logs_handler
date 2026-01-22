using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization; // IMPORTANT pour le mapping JSON

AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

var builder = WebApplication.CreateBuilder(args);

// On récupère la variable d'env et on configure Postgres
var connectionString = Environment.GetEnvironmentVariable("DB_CONN");
builder.Services.AddDbContext<LogDbContext>(opt => 
    opt.UseNpgsql(connectionString));

var app = builder.Build();

// Route pour l'insertion unitaire
app.MapPost("/store", async (LogEntry log, LogDbContext db) => {
    db.Logs.Add(log);
    await db.SaveChangesAsync();
    return Results.Created("/", log);
});

// Route Bulk (Optimisée pour tes 40 000 lignes)
app.MapPost("/store-bulk", async (List<LogEntry> logs, LogDbContext db) => {
    if (logs == null || !logs.Any()) {
        return Results.BadRequest("La liste de logs est vide ou mal désérialisée.");
    }

    Console.WriteLine($"[BATCH] Tentative d'insertion de {logs.Count} logs. Premier Hash: {logs[0].LogHash}");

    try {
        await db.Logs.AddRangeAsync(logs);
        await db.SaveChangesAsync();
        return Results.Ok(new { count = logs.Count });
    }
    catch (Microsoft.EntityFrameworkCore.DbUpdateException dbEx) {
        // Erreur spécifique à la base de données (Doublons, Violation de contrainte)
        var message = dbEx.InnerException?.Message ?? dbEx.Message;
        Console.WriteLine($"[DATABASE ERROR] {message}");
        return Results.Problem($"Erreur DB: {message}");
    }
    catch (Exception ex) {
        // Erreur générique
        Console.WriteLine($"[SERVER ERROR] {ex.GetType().Name}: {ex.Message}");
        return Results.Problem(ex.Message);
    }
});

app.MapGet("/logs", async (string? search, LogDbContext db) => {
    var query = db.Logs.AsQueryable();

    if (!string.IsNullOrEmpty(search))
    {
        var s = $"%{search}%";
        // On cherche partout : Titre, Source, Destination, Status, Action, Commentaire...
        query = query.Where(x => 
            EF.Functions.ILike(x.Title, s) || 
            EF.Functions.ILike(x.SourcePath, s) || 
            EF.Functions.ILike(x.DestinationUrl, s) || 
            EF.Functions.ILike(x.Status, s) || 
            EF.Functions.ILike(x.MigrationAction, s) ||
            EF.Functions.ILike(x.Comment, s) ||
            EF.Functions.ILike(x.ErrorCode, s) ||
            EF.Functions.ILike(x.ItemType, s)
        );
    }

    return await query
        .OrderByDescending(x => x.MigrationStartTime)
        .Take(200) // On remonte un peu plus de résultats pour la recherche
        .ToListAsync();
});

app.MapGet("/logs/hashes", async (DateTime date, LogDbContext db) => {
    // On définit le début et la fin de la journée
    var start = date.Date;
    var end = start.AddDays(1);

    // SQL : SELECT log_hash FROM migration_logs WHERE migration_start_time >= start AND ...
    var existingHashes = await db.Logs
        .Where(x => x.MigrationStartTime >= start && x.MigrationStartTime < end)
        .Select(x => x.LogHash)
        .ToListAsync();

    return Results.Ok(existingHashes);
});

app.Run();

// --- Modèle avec Mapping SQL ---

[Table("migration_logs")]
public class LogEntry
{
    [Key] // Définit la clé primaire
    [Column("log_hash")]
    [JsonPropertyName("log_hash")] // Lit le "log_hash" du dictionnaire Python
    public string LogHash { get; set; } = null!;

    [Column("migration_start_time")]
    [JsonPropertyName("migration_start_time")]
    public DateTime MigrationStartTime { get; set; }

    [Column("sub_job_id")]
    [JsonPropertyName("sub_job_id")]
    public string? SubJobId { get; set; }

    [Column("title")]
    [JsonPropertyName("title")]
    public string? Title { get; set; }

    [Column("item_type")]
    [JsonPropertyName("item_type")]
    public string? ItemType { get; set; }

    [Column("source_id")]
    [JsonPropertyName("source_id")]
    public string? SourceId { get; set; }

    [Column("source_path")]
    [JsonPropertyName("source_path")]
    public string? SourcePath { get; set; }

    [Column("destination_id")]
    [JsonPropertyName("destination_id")]
    public string? DestinationId { get; set; }

    [Column("destination_url")]
    [JsonPropertyName("destination_url")]
    public string? DestinationUrl { get; set; }

    [Column("item_size")]
    [JsonPropertyName("item_size")]
    public string? ItemSize { get; set; }

    [Column("status")]
    [JsonPropertyName("status")]
    public string? Status { get; set; }

    [Column("migration_action")]
    [JsonPropertyName("migration_action")]
    public string? MigrationAction { get; set; }

    [Column("comment")]
    [JsonPropertyName("comment")]
    public string? Comment { get; set; }

    [Column("error_code")]
    [JsonPropertyName("error_code")]
    public string? ErrorCode { get; set; }
}

class LogDbContext : DbContext {
    public LogDbContext(DbContextOptions<LogDbContext> options) : base(options) { }
    public DbSet<LogEntry> Logs => Set<LogEntry>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LogEntry>().HasKey(x => x.LogHash);
    }
}