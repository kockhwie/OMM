using System.Text.Json;
using OMM.CrystalBall.Evaluation;

internal static class Program
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private static async Task<int> Main(string[] args)
    {
        if (args.Length == 1 && args[0] is "--help" or "-h")
        {
            PrintUsage();
            return 0;
        }

        try
        {
            var options = ParseArguments(args);
            var corpusPath = Path.GetFullPath(options.CorpusPath ?? Path.Combine(AppContext.BaseDirectory, "GoldenQuestionCases.json"));
            var inputPath = Path.GetFullPath(options.InputPath);
            var outputPath = Path.GetFullPath(options.OutputPath);

            var corpusJson = await File.ReadAllTextAsync(corpusPath);
            var runJson = await File.ReadAllTextAsync(inputPath);
            var corpus = JsonSerializer.Deserialize<GoldenQuestionCorpus>(corpusJson, JsonOptions)
                ?? throw new InvalidDataException("Golden corpus JSON deserialized to null.");
            var run = JsonSerializer.Deserialize<EvaluationRunInput>(runJson, JsonOptions)
                ?? throw new InvalidDataException("Evaluation input JSON deserialized to null.");

            var report = EvaluationRunner.Evaluate(corpus, run, DateTimeOffset.UtcNow);
            var outputDirectory = Path.GetDirectoryName(outputPath);
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            await File.WriteAllTextAsync(outputPath, JsonSerializer.Serialize(report, JsonOptions));
            Console.WriteLine($"Evaluation report written to {outputPath}");

            return report.CapturedCaseCount != report.GoldenCaseCount ||
                   report.Dimensions.Any(dimension => dimension.Failed > 0)
                ? 1
                : 0;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException)
        {
            Console.Error.WriteLine($"Evaluation failed: {exception.Message}");
            return 2;
        }
    }

    private static EvaluationCommandOptions ParseArguments(string[] args)
    {
        string? inputPath = null;
        string? outputPath = null;
        string? corpusPath = null;

        for (var index = 0; index < args.Length; index++)
        {
            var option = args[index];
            if (index + 1 >= args.Length || args[index + 1].StartsWith("--", StringComparison.Ordinal))
            {
                throw new ArgumentException($"Option '{option}' requires a value.");
            }

            var value = args[++index];
            switch (option)
            {
                case "--input" when inputPath is null:
                    inputPath = value;
                    break;
                case "--output" when outputPath is null:
                    outputPath = value;
                    break;
                case "--corpus" when corpusPath is null:
                    corpusPath = value;
                    break;
                default:
                    throw new ArgumentException($"Unknown or duplicate option '{option}'.");
            }
        }

        if (string.IsNullOrWhiteSpace(inputPath) || string.IsNullOrWhiteSpace(outputPath))
        {
            throw new ArgumentException("Both --input and --output are required.");
        }

        return new EvaluationCommandOptions(inputPath, outputPath, corpusPath);
    }

    private static void PrintUsage() =>
        Console.WriteLine("Usage: OMM.CrystalBall.Evaluation --input <run.json> --output <report.json> [--corpus <golden-corpus.json>]");

    private sealed record EvaluationCommandOptions(string InputPath, string OutputPath, string? CorpusPath);
}
