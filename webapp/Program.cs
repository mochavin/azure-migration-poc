using System.Text;
using Azure.Storage.Blobs;
using MySqlConnector;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod());
});

var app = builder.Build();
app.UseCors();

const string DefaultContainerName = "env-dashboard";

string GetRegion() =>
    Environment.GetEnvironmentVariable("APP_REGION") ?? "unknown";

bool IsWriteAllowed() =>
    string.Equals(Environment.GetEnvironmentVariable("ALLOW_WRITE"), "true", StringComparison.OrdinalIgnoreCase);

string GetMySqlConnectionString() =>
    Environment.GetEnvironmentVariable("MYSQL_CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("MySql")
    ?? string.Empty;

string GetStorageConnectionString() =>
    Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
    ?? builder.Configuration.GetConnectionString("BlobStorage")
    ?? string.Empty;

string GetContainerName() =>
    Environment.GetEnvironmentVariable("BLOB_CONTAINER_NAME") ?? DefaultContainerName;

string ExtractDbHost(string connectionString)
{
    if (string.IsNullOrWhiteSpace(connectionString)) return "not-configured";
    try
    {
        var csb = new MySqlConnectionStringBuilder(connectionString);
        return string.IsNullOrWhiteSpace(csb.Server) ? "unknown" : csb.Server;
    }
    catch
    {
        return "invalid-connection-string";
    }
}

app.MapGet("/api/status", async (CancellationToken ct) =>
{
    var region = GetRegion();
    var mysqlConnStr = GetMySqlConnectionString();
    var storageConnStr = GetStorageConnectionString();
    var containerName = GetContainerName();
    var dbHost = ExtractDbHost(mysqlConnStr);
    var timestamp = DateTime.UtcNow;

    long? dbCount = null;
    int? blobCount = null;
    var errors = new List<string>();

    // 1. MySQL check (+ optional write)
    try
    {
        if (string.IsNullOrWhiteSpace(mysqlConnStr))
            throw new InvalidOperationException("MYSQL_CONNECTION_STRING is not set.");

        await using var conn = new MySqlConnection(mysqlConnStr);
        await conn.OpenAsync(ct);

        if (IsWriteAllowed())
        {
            await using var insertCmd = new MySqlCommand(
                "INSERT INTO heartbeats (created_at, source_region) VALUES (UTC_TIMESTAMP(), @region);",
                conn);
            insertCmd.Parameters.AddWithValue("@region", region);
            await insertCmd.ExecuteNonQueryAsync(ct);
        }

        await using var countCmd = new MySqlCommand("SELECT COUNT(*) FROM heartbeats;", conn);
        dbCount = Convert.ToInt64(await countCmd.ExecuteScalarAsync(ct));
    }
    catch (Exception ex)
    {
        errors.Add($"MySQL: {ex.Message}");
    }

    // 2. Azure Blob Storage check
    try
    {
        if (string.IsNullOrWhiteSpace(storageConnStr))
            throw new InvalidOperationException("AZURE_STORAGE_CONNECTION_STRING is not set.");

        var containerClient = new BlobContainerClient(storageConnStr, containerName);
        if (await containerClient.ExistsAsync(ct))
        {
            var count = 0;
            await foreach (var _ in containerClient.GetBlobsAsync(cancellationToken: ct))
            {
                count++;
            }
            blobCount = count;
        }
        else
        {
            blobCount = 0;
        }
    }
    catch (Exception ex)
    {
        errors.Add($"Storage: {ex.Message}");
    }

    var payload = new
    {
        region,
        dbHost,
        dbStatus = dbCount,
        blobCount,
        timestamp = timestamp.ToString("O"),
        error = errors.Count > 0 ? string.Join(" | ", errors) : null
    };

    return errors.Count > 0
        ? Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable)
        : Results.Ok(payload);
});

app.MapPost("/api/upload", async (CancellationToken ct) =>
{
    var region = GetRegion();
    var storageConnStr = GetStorageConnectionString();
    var containerName = GetContainerName();

    if (string.IsNullOrWhiteSpace(storageConnStr))
    {
        return Results.Problem(
            detail: "AZURE_STORAGE_CONNECTION_STRING is not set.",
            statusCode: StatusCodes.Status500InternalServerError);
    }

    var containerClient = new BlobContainerClient(storageConnStr, containerName);
    await containerClient.CreateIfNotExistsAsync(cancellationToken: ct);

    var now = DateTime.UtcNow;
    var safeRegion = region.ToLowerInvariant().Replace(" ", "-");
    var fileName = $"dummy-{safeRegion}-{now:yyyyMMddHHmmss}-{Guid.NewGuid().ToString("N")[..6]}.txt";
    var content = $"Azure Cross-Region Migration PoC\nRegion: {region}\nTimestamp (UTC): {now:O}\n";

    var blobClient = containerClient.GetBlobClient(fileName);
    using var stream = new MemoryStream(Encoding.UTF8.GetBytes(content));
    await blobClient.UploadAsync(stream, overwrite: true, cancellationToken: ct);

    return Results.Ok(new
    {
        fileName,
        container = containerName,
        region,
        timestamp = now.ToString("O")
    });
});

app.Run();
