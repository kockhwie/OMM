using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using OMM.Admin.Data;
using OMM.Shared.Models.Finance;

namespace OMM.Admin.Services.Admin;

public sealed record BnmFxImportRow(int LineNumber, DateOnly RateDate, string CurrencyCode, decimal Rate, bool AlreadyExists);

public sealed record BnmFxImportPreview(
    DateOnly FromDate,
    DateOnly ToDate,
    string FileSha256,
    IReadOnlyList<BnmFxImportRow> Rows,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> ExcludedCurrencies)
{
    public int InsertCount => Rows.Count(row => !row.AlreadyExists);
    public int ExistingCount => Rows.Count(row => row.AlreadyExists);
    public bool CanApply => Errors.Count == 0 && InsertCount > 0;
}

public sealed record BnmFxCsvParseResult(
    IReadOnlyList<BnmFxImportRow> Rows,
    IReadOnlyList<string> Errors,
    IReadOnlyList<string> ExcludedCurrencies);

public sealed record BnmFxImportResult(int InsertedCount, int SkippedExistingCount);

public sealed class BnmFxCsvImportService(IDbContextFactory<MasterDataDbContext> dbContextFactory)
{
    public const long MaximumFileBytes = 10 * 1024 * 1024;
    public const string DatasetPageUrl = "https://data.bnm.gov.my/data-catalogue/exchangerates_daily_1200";
    public const string DatasetCsvUrl = "https://data.bnm.gov.my/dataset/exchangerates_daily_1200.csv";
    public const string TermsUrl = "https://data.bnm.gov.my/terms-of-use";
    public const string SourceReference = "Source: Bank Negara Malaysia";

    private const string SourceNotes = "Daily Exchange Rates (1200), middle rate; MYR per one unit of foreign currency. Data and information are subject to Terms of Use for BNM Datasets.";
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);

    public async Task<BnmFxImportPreview> PreviewAsync(
        byte[] fileContents,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken = default)
    {
        ValidateFile(fileContents);
        ValidateDateRange(fromDate, toDate);
        var csv = DecodeUtf8(fileContents);

        await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        return await BuildPreviewAsync(db, fileContents, csv, fromDate, toDate, cancellationToken);
    }

    public async Task<BnmFxImportResult> ApplyAsync(
        byte[] fileContents,
        string fileName,
        DateOnly fromDate,
        DateOnly toDate,
        BnmFxImportPreview reviewedPreview,
        string adminUserId,
        CancellationToken cancellationToken = default)
    {
        ValidateFile(fileContents);
        ValidateDateRange(fromDate, toDate);
        ArgumentNullException.ThrowIfNull(reviewedPreview);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.Length > 255)
        {
            throw new ArgumentException("A valid CSV file name is required.", nameof(fileName));
        }
        if (string.IsNullOrWhiteSpace(adminUserId))
        {
            throw new ArgumentException("A verified Admin user is required to apply FX rates.", nameof(adminUserId));
        }
        if (!reviewedPreview.CanApply
            || reviewedPreview.FromDate != fromDate
            || reviewedPreview.ToDate != toDate
            || !string.Equals(reviewedPreview.FileSha256, Convert.ToHexString(SHA256.HashData(fileContents)), StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The selected file or date range changed after preview. Preview the import again before applying it.");
        }

        var csv = DecodeUtf8(fileContents);
        await using var strategyDb = await dbContextFactory.CreateDbContextAsync(cancellationToken);
        var strategy = strategyDb.Database.CreateExecutionStrategy();
        var result = new BnmFxImportResult(0, 0);

        await strategy.ExecuteAsync(async () =>
        {
            await using var db = await dbContextFactory.CreateDbContextAsync(cancellationToken);
            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

            var currentPreview = await BuildPreviewAsync(db, fileContents, csv, fromDate, toDate, cancellationToken);
            if (!PreviewsMatch(reviewedPreview, currentPreview) || !currentPreview.CanApply)
            {
                throw new InvalidOperationException("FX reference data changed after preview. Review the refreshed preview before applying the import.");
            }

            var rowsToInsert = currentPreview.Rows.Where(row => !row.AlreadyExists).ToList();
            var now = DateTimeOffset.UtcNow;
            db.FxRates.AddRange(rowsToInsert.Select(row => new FxRateEntity
            {
                FromCurrencyCode = row.CurrencyCode,
                ToCurrencyCode = "MYR",
                Rate = row.Rate,
                RateDate = row.RateDate,
                SourceReference = SourceReference,
                SourceUrl = DatasetPageUrl,
                Notes = $"{SourceNotes} Imported from file: {Path.GetFileName(fileName)}. Terms: {TermsUrl}.",
                IsActive = true,
                CreatedAt = now,
                CreatedByUserId = adminUserId,
                IsDeleted = false
            }));

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            result = new BnmFxImportResult(rowsToInsert.Count, currentPreview.ExistingCount);
        });

        return result;
    }

    private static async Task<BnmFxImportPreview> BuildPreviewAsync(
        MasterDataDbContext db,
        byte[] fileContents,
        string csv,
        DateOnly fromDate,
        DateOnly toDate,
        CancellationToken cancellationToken)
    {
        var activeCurrencies = await db.Currencies
            .AsNoTracking()
            .Where(currency => currency.IsActive)
            .Select(currency => currency.Code)
            .ToListAsync(cancellationToken);
        var activeCodes = activeCurrencies.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!activeCodes.Contains("MYR"))
        {
            throw new InvalidOperationException("MYR must be active in the currency master before importing BNM exchange rates.");
        }

        var parsed = ParseCsv(csv, activeCodes, fromDate, toDate);
        var sourceCodes = parsed.Rows.Select(row => row.CurrencyCode).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var existingKeys = new HashSet<(string CurrencyCode, DateOnly RateDate)>();
        if (sourceCodes.Length > 0)
        {
            var existingRates = await db.FxRates.IgnoreQueryFilters()
                .AsNoTracking()
                .Where(rate => sourceCodes.Contains(rate.FromCurrencyCode)
                    && rate.ToCurrencyCode == "MYR"
                    && rate.RateDate >= fromDate
                    && rate.RateDate <= toDate)
                .Select(rate => new { rate.FromCurrencyCode, rate.RateDate })
                .ToListAsync(cancellationToken);
            existingKeys = existingRates
                .Select(rate => (rate.FromCurrencyCode.ToUpperInvariant(), rate.RateDate))
                .ToHashSet();
        }

        var rows = parsed.Rows
            .Select(row => row with { AlreadyExists = existingKeys.Contains((row.CurrencyCode, row.RateDate)) })
            .ToArray();

        return new BnmFxImportPreview(
            fromDate,
            toDate,
            Convert.ToHexString(SHA256.HashData(fileContents)),
            rows,
            parsed.Errors,
            parsed.ExcludedCurrencies);
    }

    public static BnmFxCsvParseResult ParseCsv(
        string csv,
        IReadOnlySet<string> activeCurrencyCodes,
        DateOnly fromDate,
        DateOnly toDate)
    {
        ArgumentNullException.ThrowIfNull(csv);
        ArgumentNullException.ThrowIfNull(activeCurrencyCodes);
        ValidateDateRange(fromDate, toDate);
        var activeCodes = activeCurrencyCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);
        using var reader = new StringReader(csv);
        var headerLine = reader.ReadLine();
        if (string.IsNullOrWhiteSpace(headerLine))
        {
            throw new InvalidDataException("The selected file is empty.");
        }

        var headers = ParseCsvLine(headerLine);
        headers[0] = headers[0].TrimStart('\uFEFF');
        var normalizedHeaders = headers.Select(header => header.Trim()).ToArray();
        var dateIndex = Array.FindIndex(normalizedHeaders, header => string.Equals(header, "date", StringComparison.OrdinalIgnoreCase));
        var rateTypeIndex = Array.FindIndex(normalizedHeaders, header => string.Equals(header, "rate_type", StringComparison.OrdinalIgnoreCase));
        if (dateIndex < 0 || rateTypeIndex < 0)
        {
            throw new InvalidDataException("The CSV must be the BNM Daily Exchange Rates (1200) dataset with date and rate_type columns.");
        }
        if (normalizedHeaders.Distinct(StringComparer.OrdinalIgnoreCase).Count() != normalizedHeaders.Length)
        {
            throw new InvalidDataException("The CSV contains duplicate column names.");
        }

        var currencyColumns = normalizedHeaders
            .Select((header, index) => (Header: header.ToUpperInvariant(), Index: index))
            .Where(column => IsCurrencyCode(column.Header) && activeCodes.Contains(column.Header) && column.Header != "MYR")
            .ToArray();
        if (currencyColumns.Length == 0)
        {
            throw new InvalidDataException("The CSV has no currency columns that are active in the currency master (excluding MYR).");
        }

        var excludedCurrencies = normalizedHeaders
            .Where(header => IsCurrencyCode(header.ToUpperInvariant())
                && !activeCodes.Contains(header)
                && header != "MYR")
            .Select(header => header.ToUpperInvariant())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(currency => currency, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var rows = new List<BnmFxImportRow>();
        var errors = new List<string>();
        var seenKeys = new HashSet<(DateOnly Date, string CurrencyCode)>();
        var lineNumber = 1;
        while (reader.ReadLine() is { } line)
        {
            lineNumber++;
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string[] cells;
            try
            {
                cells = ParseCsvLine(line);
            }
            catch (FormatException exception)
            {
                AddError(errors, $"Line {lineNumber}: {exception.Message}");
                continue;
            }

            if (cells.Length != normalizedHeaders.Length)
            {
                AddError(errors, $"Line {lineNumber}: expected {normalizedHeaders.Length} fields but found {cells.Length}.");
                continue;
            }
            if (!string.Equals(cells[rateTypeIndex].Trim(), "middle", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            if (!DateOnly.TryParseExact(cells[dateIndex].Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var rateDate))
            {
                AddError(errors, $"Line {lineNumber}: date must use yyyy-MM-dd format.");
                continue;
            }
            if (rateDate < fromDate || rateDate > toDate)
            {
                continue;
            }

            foreach (var column in currencyColumns)
            {
                var value = cells[column.Index].Trim();
                if (value.Length == 0)
                {
                    continue;
                }
                if (!decimal.TryParse(value, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)
                    || rate <= 0m)
                {
                    AddError(errors, $"Line {lineNumber}: {column.Header} must contain a positive decimal rate or be blank.");
                    continue;
                }
                if (!seenKeys.Add((rateDate, column.Header)))
                {
                    AddError(errors, $"Line {lineNumber}: duplicate middle rate for {column.Header} on {rateDate:yyyy-MM-dd}.");
                    continue;
                }

                rows.Add(new BnmFxImportRow(lineNumber, rateDate, column.Header, rate, AlreadyExists: false));
            }
        }

        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add("No BNM middle rates for active currencies were found in the selected date range.");
        }

        return new BnmFxCsvParseResult(rows, errors, excludedCurrencies);
    }

    private static string[] ParseCsvLine(string line)
    {
        var fields = new List<string>();
        var field = new StringBuilder();
        var insideQuotes = false;
        var closedQuote = false;

        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (insideQuotes)
            {
                if (character == '"' && index + 1 < line.Length && line[index + 1] == '"')
                {
                    field.Append('"');
                    index++;
                }
                else if (character == '"')
                {
                    insideQuotes = false;
                    closedQuote = true;
                }
                else
                {
                    field.Append(character);
                }
                continue;
            }

            if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
                closedQuote = false;
            }
            else if (character == '"' && field.Length == 0 && !closedQuote)
            {
                insideQuotes = true;
            }
            else if (closedQuote && !char.IsWhiteSpace(character))
            {
                throw new FormatException("Unexpected text follows a quoted field.");
            }
            else if (character == '"')
            {
                throw new FormatException("A quote appeared inside an unquoted field.");
            }
            else
            {
                field.Append(character);
            }
        }

        if (insideQuotes)
        {
            throw new FormatException("A quoted field was not closed.");
        }

        fields.Add(field.ToString());
        return fields.ToArray();
    }

    private static bool IsCurrencyCode(string value) =>
        value.Length == 3 && value.All(char.IsAsciiLetter);

    private static void AddError(List<string> errors, string error)
    {
        if (errors.Count < 100)
        {
            errors.Add(error);
        }
        else if (errors.Count == 100)
        {
            errors.Add("Additional validation errors were omitted.");
        }
    }

    private static bool PreviewsMatch(BnmFxImportPreview expected, BnmFxImportPreview current) =>
        expected.FromDate == current.FromDate
        && expected.ToDate == current.ToDate
        && string.Equals(expected.FileSha256, current.FileSha256, StringComparison.Ordinal)
        && expected.Rows.SequenceEqual(current.Rows)
        && expected.Errors.SequenceEqual(current.Errors)
        && expected.ExcludedCurrencies.SequenceEqual(current.ExcludedCurrencies, StringComparer.OrdinalIgnoreCase);

    private static string DecodeUtf8(byte[] fileContents)
    {
        try
        {
            return StrictUtf8.GetString(fileContents);
        }
        catch (DecoderFallbackException exception)
        {
            throw new InvalidDataException("The BNM CSV must be encoded as UTF-8.", exception);
        }
    }

    private static void ValidateFile(byte[] fileContents)
    {
        ArgumentNullException.ThrowIfNull(fileContents);
        if (fileContents.Length == 0 || fileContents.LongLength > MaximumFileBytes)
        {
            throw new ArgumentException("The BNM CSV must be between 1 byte and 10 MB.", nameof(fileContents));
        }
    }

    private static void ValidateDateRange(DateOnly fromDate, DateOnly toDate)
    {
        if (fromDate > toDate)
        {
            throw new ArgumentException("The start date must be on or before the end date.", nameof(fromDate));
        }
    }

}
