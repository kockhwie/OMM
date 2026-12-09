using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using OMM.Admin.Data;
using OMM.Admin.Services.Admin;

var adminProjectDirectory = Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, "OMM.Admin"));
var configuration = new ConfigurationBuilder()
    .SetBasePath(adminProjectDirectory)
    .AddJsonFile("appsettings.json", optional: true)
    .AddJsonFile("appsettings.Development.json", optional: true)
    .AddUserSecrets<MasterDataDbContext>(optional: true)
    .AddEnvironmentVariables()
    .Build();

var connectionString = configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("The Admin default database connection string is not configured.");
var options = new DbContextOptionsBuilder<MasterDataDbContext>()
    .UseNpgsql(connectionString)
    .Options;
var factory = new PooledDbContextFactory<MasterDataDbContext>(options);

await using (var db = await factory.CreateDbContextAsync())
{
    var connection = db.Database.GetDbConnection();
    await connection.OpenAsync();
    await using var command = connection.CreateCommand();
    command.CommandText = "SELECT current_database(), COALESCE(inet_server_addr()::text, 'local socket'), inet_server_port()";
    await using var reader = await command.ExecuteReaderAsync();
    if (!await reader.ReadAsync())
    {
        throw new InvalidOperationException("Could not verify the connected database target.");
    }

    Console.WriteLine($"Database target: {reader.GetString(0)} at {reader.GetString(1)}:{reader.GetInt32(2)}");
}

using var httpClient = new HttpClient();
httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("OMM Admin BNM FX import preview");
var fileContents = await httpClient.GetByteArrayAsync(BnmFxCsvImportService.DatasetCsvUrl);
var preview = await new BnmFxCsvImportService(factory).PreviewAsync(
    fileContents,
    new DateOnly(2025, 12, 9),
    new DateOnly(2026, 12, 9));

Console.WriteLine($"CSV bytes: {fileContents.Length:N0}");
Console.WriteLine($"Preview rows: {preview.Rows.Count:N0}; new: {preview.InsertCount:N0}; existing: {preview.ExistingCount:N0}; errors: {preview.Errors.Count:N0}");
Console.WriteLine($"Can apply: {preview.CanApply}");
foreach (var error in preview.Errors)
{
    Console.WriteLine($"ERROR: {error}");
}
foreach (var row in preview.Rows.Take(5))
{
    Console.WriteLine($"{row.RateDate:yyyy-MM-dd} {row.CurrencyCode}/MYR {row.Rate}");
}
