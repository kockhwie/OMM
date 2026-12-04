using System.Text;
using OMM.Shared.Models.MasterData;

namespace OMM.Shared.Imports;

public static class StockCatalogCsvParser
{
    private static readonly string[] RequiredHeaders =
    [
        "country_code",
        "exchange_code",
        "market_code",
        "symbol",
        "security_type",
        "short_name_en",
        "currency_code"
    ];

    public static StockCatalogCsvParseResult Parse(string csv, int maximumRows = 20_000)
    {
        ArgumentNullException.ThrowIfNull(csv);
        var records = ParseRecords(csv);
        if (records.Count == 0)
        {
            return new StockCatalogCsvParseResult([], ["The CSV file is empty."]);
        }

        var headers = records[0].Fields
            .Select((header, index) => (Name: NormalizeHeader(header), Index: index))
            .ToArray();
        var duplicateHeaders = headers
            .GroupBy(header => header.Name, StringComparer.OrdinalIgnoreCase)
            .Where(group => group.Count() > 1)
            .Select(group => group.Key)
            .ToArray();
        if (duplicateHeaders.Length > 0)
        {
            return new StockCatalogCsvParseResult([], [$"Duplicate CSV header(s): {string.Join(", ", duplicateHeaders)}."]);
        }

        var headerIndexes = headers.ToDictionary(header => header.Name, header => header.Index, StringComparer.OrdinalIgnoreCase);
        var missingHeaders = RequiredHeaders.Where(header => !headerIndexes.ContainsKey(header)).ToArray();
        if (missingHeaders.Length > 0)
        {
            return new StockCatalogCsvParseResult([], [$"Missing required CSV header(s): {string.Join(", ", missingHeaders)}."]);
        }

        var rows = new List<StockCatalogImportRow>();
        var errors = new List<string>();
        foreach (var record in records.Skip(1))
        {
            if (record.Fields.Count == 1 && string.IsNullOrWhiteSpace(record.Fields[0]))
            {
                continue;
            }

            if (rows.Count >= maximumRows)
            {
                errors.Add($"CSV exceeds the maximum of {maximumRows:N0} data rows.");
                break;
            }

            if (record.Fields.Count != headers.Length)
            {
                errors.Add($"Line {record.LineNumber}: expected {headers.Length} columns but found {record.Fields.Count}.");
                continue;
            }

            string? Get(string name) => headerIndexes.TryGetValue(name, out var index)
                ? record.Fields[index].Trim()
                : null;

            rows.Add(new StockCatalogImportRow(
                record.LineNumber,
                Get("stock_id"),
                Get("predecessor_stock_id"),
                Get("country_code"),
                Get("exchange_code"),
                Get("market_code"),
                Get("symbol"),
                Get("security_type"),
                Get("short_name_en"),
                Get("legal_name_en"),
                Get("legal_name_zh_tw"),
                Get("legal_name_zh_cn"),
                Get("currency_code"),
                Get("sector_code"),
                Get("subsector_code"),
                Get("isin_code"),
                Get("ric_code"),
                Get("yahoo_symbol"),
                Get("is_active"),
                Get("aliases"),
                Get("listing_effective_from"),
                Get("listing_ended_on"),
                Get("listing_change_note"),
                Get("warrant_underlying_symbol"),
                Get("warrant_underlying_market_code"),
                Get("warrant_expiry_date"),
                Get("warrant_exercise_price"),
                Get("warrant_conversion_ratio"),
                Get("price_as_of_date"),
                Get("price")));
        }

        if (rows.Count == 0 && errors.Count == 0)
        {
            errors.Add("The CSV contains a header but no data rows.");
        }

        return new StockCatalogCsvParseResult(rows, errors);
    }

    private static List<CsvRecord> ParseRecords(string csv)
    {
        var records = new List<CsvRecord>();
        var fields = new List<string>();
        var field = new StringBuilder();
        var inQuotes = false;
        var lineNumber = 1;
        var recordLineNumber = 1;

        for (var index = 0; index < csv.Length; index++)
        {
            var character = csv[index];
            if (inQuotes)
            {
                if (character == '"')
                {
                    if (index + 1 < csv.Length && csv[index + 1] == '"')
                    {
                        field.Append('"');
                        index++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(character);
                    if (character == '\n')
                    {
                        lineNumber++;
                    }
                }

                continue;
            }

            if (character == '"' && field.Length == 0)
            {
                inQuotes = true;
            }
            else if (character == ',')
            {
                fields.Add(field.ToString());
                field.Clear();
            }
            else if (character is '\r' or '\n')
            {
                fields.Add(field.ToString());
                field.Clear();
                records.Add(new CsvRecord(recordLineNumber, fields));
                fields = [];
                if (character == '\r' && index + 1 < csv.Length && csv[index + 1] == '\n')
                {
                    index++;
                }
                lineNumber++;
                recordLineNumber = lineNumber;
            }
            else
            {
                field.Append(character);
            }
        }

        if (inQuotes)
        {
            throw new FormatException($"Line {recordLineNumber}: quoted field is not closed.");
        }

        if (field.Length > 0 || fields.Count > 0)
        {
            fields.Add(field.ToString());
            records.Add(new CsvRecord(recordLineNumber, fields));
        }

        return records;
    }

    private static string NormalizeHeader(string header) =>
        header.Trim().TrimStart('\uFEFF').Replace(' ', '_').Replace('-', '_').ToLowerInvariant();

    private sealed record CsvRecord(int LineNumber, IReadOnlyList<string> Fields);
}
